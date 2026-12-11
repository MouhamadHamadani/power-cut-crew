using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Net
{
    /// <summary>
    /// Development builds only: what the bytes this machine sends are made of. Every payload handed to the transport is an NGO batch
    /// (a 16-byte header, then messages: bit-packed type and size, then the body); each message is put in a category: one per
    /// <see cref="SnapshotStream"/> (snap:&lt;object&gt;), NetworkVariable deltas per NetworkBehaviour type (nv:&lt;type&gt;), RPCs by name
    /// (rpc:&lt;type&gt;.&lt;method&gt;), NetworkTransform (transform:&lt;type&gt;) and every other NGO message by its type (ngo:&lt;message&gt;).
    /// The batch headers are their own category, so the categories add up to the transport total. Reads NGO internals by reflection.
    /// </summary>
    public static class UploadBreakdown
    {
        public const string BatchHeaders = "batch headers";
        private const int BatchHeaderSize = 16;

        private class Tally { public long Bytes, Messages; }

        private static readonly Dictionary<string, Tally> _all = new Dictionary<string, Tally>();
        private static readonly Dictionary<string, Dictionary<string, Tally>> _byPhase = new Dictionary<string, Dictionary<string, Tally>>();
        private static readonly Dictionary<string, double> _phaseSeconds = new Dictionary<string, double>();
        private static readonly Dictionary<Type, Dictionary<uint, string>> _rpcNames = new Dictionary<Type, Dictionary<uint, string>>();
        private static readonly object _lock = new object();
        private static Type[] _messageTypes;
        private static MethodInfo _hash32;
        private static FieldInfo _children;
        private static readonly Dictionary<string, Tally> _secondTally = new Dictionary<string, Tally>();
        private static Dictionary<string, Tally> _peak = new Dictionary<string, Tally>();
        private static long _second = -1, _secondBytes, _peakBytes;
        private static string _peakAt = "";
        private static int _restLogged;
        private static string _phase = "start";
        private static double _phaseSince = -1;

        public static bool Enabled => Debug.isDebugBuild;

        /// <summary>The part of the run the next bytes belong to (the shift sets it: shift1..shiftN while one runs, between otherwise).</summary>
        public static void SetPhase(string phase)
        {
            lock (_lock)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (_phaseSince >= 0) { _phaseSeconds[_phase] = (_phaseSeconds.TryGetValue(_phase, out double s) ? s : 0) + (now - _phaseSince); }
                _phase = phase;
                _phaseSince = now;
            }
        }

        public static void Count(ArraySegment<byte> payload, NetworkDelivery delivery)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || payload.Count < BatchHeaderSize) { return; }
            lock (_lock)
            {
                if (_phaseSince < 0) { _phaseSince = Time.realtimeSinceStartupAsDouble; }
                Add(BatchHeaders + " (" + delivery + ")", BatchHeaderSize);
                int count = BitConverter.ToUInt16(payload.Array, payload.Offset + 2);
                int parsed = BatchHeaderSize, i = 0;
                using (var reader = new FastBufferReader(payload, Allocator.Temp))
                {
                    try
                    {
                        reader.Seek(BatchHeaderSize);
                        for (; i < count && reader.Position < reader.Length; i++)
                        {
                            int start = reader.Position;
                            ByteUnpacker.ReadValueBitPacked(reader, out uint type);
                            ByteUnpacker.ReadValueBitPacked(reader, out uint size);
                            int body = reader.Position;
                            if (body + (int)size > reader.Length) { break; }
                            string category;
                            try { category = Categorize(nm, type, reader, (int)size); }
                            catch (Exception) { category = "unparsed"; }
                            Add(category, body - start + (int)size);
                            parsed = body + (int)size;
                            reader.Seek(parsed);
                        }
                    }
                    catch (Exception) { }
                }
                if (parsed < payload.Count)
                {
                    // every message read: the rest is the batch rounded up to 8 bytes (NGO's writer)
                    bool padding = i == count && payload.Count - parsed < 8;
                    Add(padding ? "batch padding" : "unparsed", payload.Count - parsed);
                    if (!padding && _restLogged++ < 5) { Debug.Log($"[Upload] {payload.Count - parsed} of {payload.Count} bytes not parsed (message {i} of {count})"); }
                }
            }
        }

        private static void Add(string category, int bytes)
        {
            // the busiest second: what it was made of (the peak kbps in the json)
            long second = (long)Time.realtimeSinceStartupAsDouble;
            if (second != _second)
            {
                if (_secondBytes > _peakBytes) { _peakBytes = _secondBytes; _peak = new Dictionary<string, Tally>(_secondTally); _peakAt = _phase + " at " + second + " s"; }
                _second = second;
                _secondBytes = 0;
                _secondTally.Clear();
            }
            _secondBytes += bytes;
            Bump(_secondTally, category, bytes);
            Bump(_all, category, bytes);
            if (!_byPhase.TryGetValue(_phase, out Dictionary<string, Tally> d)) { _byPhase[_phase] = d = new Dictionary<string, Tally>(); }
            Bump(d, category, bytes);
        }

        private static void Bump(Dictionary<string, Tally> d, string category, int bytes)
        {
            if (!d.TryGetValue(category, out Tally t)) { d[category] = t = new Tally(); }
            t.Bytes += bytes;
            t.Messages++;
        }

        private static string Categorize(NetworkManager nm, uint type, FastBufferReader reader, int size)
        {
            if (_messageTypes == null)
            {
                object mm = typeof(NetworkManager).GetField("MessageManager", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(nm);
                _messageTypes = mm?.GetType().GetProperty("MessageTypes", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(mm) as Type[];
            }
            string name = _messageTypes != null && type < _messageTypes.Length && _messageTypes[type] != null ? _messageTypes[type].Name : "type" + type;
            switch (name)
            {
                case "NamedMessage":
                {
                    reader.ReadValueSafe(out ulong _);
                    reader.ReadValueSafe(out int length);
                    if (length < 8) { return "named"; }
                    reader.ReadValueSafe(out ulong streamKey);
                    foreach (SnapshotStream s in SnapshotStream.Streams)
                    {
                        if (s.StreamKey == streamKey) { return "snap:" + (string.IsNullOrEmpty(s.Label) ? s.name.Replace("(Clone)", "") : s.Label); }
                    }
                    return "snap:?";
                }
                case "NetworkVariableDeltaMessage":
                {
                    ByteUnpacker.ReadValueBitPacked(reader, out ulong id);
                    ByteUnpacker.ReadValueBitPacked(reader, out ushort index);
                    NetworkBehaviour b = Behaviour(nm, id, index);
                    return "nv:" + (b != null ? b.GetType().Name : "?");
                }
                case "NetworkTransformMessage":
                {
                    ByteUnpacker.ReadValueBitPacked(reader, out ulong id);
                    ByteUnpacker.ReadValueBitPacked(reader, out int index);
                    NetworkBehaviour b = Behaviour(nm, id, (ushort)index);
                    NetworkObject o = b != null ? b.NetworkObject : null;
                    if (o == null) { return "transform:?"; }
                    NetworkPhysicsItem item = o.GetComponent<NetworkPhysicsItem>();
                    return "transform:" + o.name.Replace("(Clone)", "") + (item == null ? "" : item.IsHeld ? " (held)" : " (free)");
                }
                case "RpcMessage":
                case "ServerRpcMessage":
                case "ClientRpcMessage":
                {
                    if (name == "RpcMessage") { ByteUnpacker.ReadValuePacked(reader, out ulong _); }   // the sender comes first
                    ByteUnpacker.ReadValueBitPacked(reader, out ulong id);
                    ByteUnpacker.ReadValueBitPacked(reader, out ushort index);
                    ByteUnpacker.ReadValueBitPacked(reader, out uint method);
                    NetworkBehaviour b = Behaviour(nm, id, index);
                    return "rpc:" + (b != null ? b.GetType().Name + "." + RpcName(b.GetType(), method) : "?");
                }
                default:
                    return "ngo:" + name;
            }
        }

        private static NetworkBehaviour Behaviour(NetworkManager nm, ulong id, ushort index)
        {
            if (nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject o)) { return null; }
            // NGO's own GetNetworkBehaviourAtOrderIndex logs an error on a miss: read its table instead
            if (_children == null) { _children = typeof(NetworkObject).GetField("ChildNetworkBehaviours", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); }
            return _children?.GetValue(o) is Dictionary<ushort, NetworkBehaviour> d && d.TryGetValue(index, out NetworkBehaviour b) ? b : null;
        }

        /// <summary>The RPC's method name from its id: NGO hashes "&lt;module&gt; / &lt;Cecil full name&gt;" (CodeGenHelpers.Hash); unknown ids stay numbers.</summary>
        private static string RpcName(Type type, uint id)
        {
            if (!_rpcNames.TryGetValue(type, out Dictionary<uint, string> names))
            {
                _rpcNames[type] = names = new Dictionary<uint, string>();
                if (_hash32 == null) { _hash32 = typeof(NetworkManager).Assembly.GetType("Unity.Netcode.XXHash")?.GetMethod("Hash32", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null); }
                for (Type t = type; t != null && t != typeof(NetworkBehaviour); t = t.BaseType)
                {
                    foreach (MethodInfo m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (!m.Name.EndsWith("Rpc") || _hash32 == null) { continue; }
                        var sig = new StringBuilder();
                        sig.Append(m.Module.Name).Append(" / ").Append(Cecil(m.ReturnType)).Append(' ').Append(Cecil(t)).Append("::").Append(m.Name).Append('(');
                        ParameterInfo[] ps = m.GetParameters();
                        for (int i = 0; i < ps.Length; i++) { sig.Append(i > 0 ? "," : "").Append(Cecil(ps[i].ParameterType)); }
                        sig.Append(')');
                        names[(uint)_hash32.Invoke(null, new object[] { sig.ToString() })] = m.Name;
                    }
                }
            }
            return names.TryGetValue(id, out string n) ? n : "#" + id;
        }

        private static string Cecil(Type t)
        {
            if (t.IsByRef) { return Cecil(t.GetElementType()) + "&"; }
            if (t.IsArray) { return Cecil(t.GetElementType()) + "[]"; }
            return t.IsNested ? Cecil(t.DeclaringType) + "/" + t.Name : t.FullName;
        }

        /// <summary>The breakdown as json members (bytes, messages and kbps per category, then the same per phase), for net-metrics-*.json.</summary>
        public static void AppendJson(StringBuilder sb, double seconds)
        {
            lock (_lock)
            {
                SetPhase(_phase);
                sb.Append("  \"upload\": {\n");
                AppendTallies(sb, _all, seconds, "    ");
                sb.Append("  },\n  \"uploadByPhase\": {\n");
                bool first = true;
                foreach (KeyValuePair<string, Dictionary<string, Tally>> p in _byPhase)
                {
                    double s = _phaseSeconds.TryGetValue(p.Key, out double v) ? v : seconds;
                    sb.Append(first ? "" : ",\n").Append($"    \"{p.Key}\": {{\n      \"seconds\": {s.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)},\n");
                    AppendTallies(sb, p.Value, s, "      ");
                    sb.Append("    }");
                    first = false;
                }
                sb.Append($"\n  }},\n  \"uploadPeakSecond\": {{\n    \"when\": \"{_peakAt}\"{(_peak.Count > 0 ? "," : "")}\n");   // a solo host sends nothing: no comma before an empty list
                AppendTallies(sb, _peak, 1.0, "    ");
                sb.Append("  },\n");
            }
        }

        private static void AppendTallies(StringBuilder sb, Dictionary<string, Tally> d, double seconds, string indent)
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var rows = new List<KeyValuePair<string, Tally>>(d);
            rows.Sort((a, b) => b.Value.Bytes.CompareTo(a.Value.Bytes));
            for (int i = 0; i < rows.Count; i++)
            {
                Tally t = rows[i].Value;
                sb.Append(indent).Append($"\"{rows[i].Key}\": {{ \"bytes\": {t.Bytes}, \"messages\": {t.Messages}, \"kbps\": {(t.Bytes * 8.0 / 1000.0 / Math.Max(0.001, seconds)).ToString("F2", ci)} }}");
                sb.Append(i < rows.Count - 1 ? ",\n" : "\n");
            }
        }
    }
}

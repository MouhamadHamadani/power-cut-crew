using System;
using Unity.Netcode;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// One line of the summary's "Next shift" panel on the network (a NetworkList of these, written by the host when the summary opens):
    /// the building, what it asked for in the shift just played and what it will ask for, in tenths of an amp (the panel shows one decimal).
    /// </summary>
    public struct NextShiftRow : INetworkSerializable, IEquatable<NextShiftRow>
    {
        public byte Building;
        public ushort CurrentTenths, NextTenths;
        public bool IsNew;

        public float CurrentAmps => CurrentTenths / 10f;
        public float NextAmps => NextTenths / 10f;
        public bool Grows => !IsNew && NextTenths > CurrentTenths;

        public static NextShiftRow From(PreviewRow r) => new NextShiftRow
        {
            Building = (byte)Math.Max(0, Math.Min(255, r.Building)),
            CurrentTenths = Tenths(r.CurrentAmps),
            NextTenths = Tenths(r.NextAmps),
            IsNew = r.IsNew,
        };

        private static ushort Tenths(float amps) => (ushort)Math.Max(0, Math.Min(ushort.MaxValue, (int)Math.Round(amps * 10f, MidpointRounding.AwayFromZero)));

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Building);
            serializer.SerializeValue(ref CurrentTenths);
            serializer.SerializeValue(ref NextTenths);
            serializer.SerializeValue(ref IsNew);
        }

        public bool Equals(NextShiftRow o) => Building == o.Building && CurrentTenths == o.CurrentTenths && NextTenths == o.NextTenths && IsNew == o.IsNew;
    }
}

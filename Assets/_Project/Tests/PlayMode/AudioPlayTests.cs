#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PowerCutCrew.Audio;
using PowerCutCrew.Breakdowns;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using Unity.Netcode;
using Unity.Netcode.TestHelpers.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace PowerCutCrew.Tests.PlayMode
{
    /// <summary>Host only: a breakdown that starts and a cable that smokes each ask the audio manager for their cue, and spamming every cue never goes over the voice limit.</summary>
    public class AudioPlayTests : NetcodeIntegrationTest
    {
        private NetPrefabCatalog _net;
        private CoreLoopCatalog _loop;
        private GameObject _ground;
        private readonly List<SoundId> _requested = new List<SoundId>();

        protected override int NumberOfClients => 0;

        protected override void OnServerAndClientsCreated()
        {
            _net = AssetDatabase.LoadAssetAtPath<NetPrefabCatalog>("Assets/_Project/Config/NetPrefabCatalog.asset");
            _loop = Resources.Load<CoreLoopCatalog>("CoreLoopCatalog");
            m_ServerNetworkManager.AddNetworkPrefab(_net.Player.gameObject);
            m_ServerNetworkManager.AddNetworkPrefab(_loop.Generator.gameObject);
            m_ServerNetworkManager.AddNetworkPrefab(_loop.Socket.gameObject);
            m_ServerNetworkManager.AddNetworkPrefab(_loop.Cable.gameObject);
            NetworkPhysicsItem.ResetStatics();
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = new Vector3(0f, -0.5f, 0f);
            _ground.transform.localScale = new Vector3(200f, 1f, 200f);
            _requested.Clear();
            AudioManager.Requested += Note;
        }

        private void Note(SoundId id, Vector3 at) => _requested.Add(id);

        protected override IEnumerator OnTearDown()
        {
            AudioManager.Requested -= Note;
            NetworkPhysicsItem.ResetStatics();
            if (_ground != null) { Object.Destroy(_ground); }
            yield return base.OnTearDown();
        }

        private NetworkObject SpawnAt(NetworkObject prefab, Vector3 position)
        {
            return NetworkObject.InstantiateAndSpawn(prefab.gameObject, m_ServerNetworkManager, position: position, rotation: Quaternion.identity);
        }

        [UnityTest]
        public IEnumerator ABreakdownStart_AndASmokingCable_AskForTheirCues_AndTheVoiceLimitHoldsUnderSpam()
        {
            Assert.IsNotNull(AudioManager.Instance, "the audio manager is created at startup");
            Assert.IsNotNull(AudioManager.Instance.Library, "no sound library");
            NetworkObject generator = SpawnAt(_loop.Generator, new Vector3(0f, 0f, 6f));
            GeneratorNet gen = generator.GetComponent<GeneratorNet>();
            NetworkObject cableObject = SpawnAt(_loop.Cable, gen.Outlets[0].position);
            CableNet cable = cableObject.GetComponent<CableNet>();
            cable.HostInit(0);
            yield return new WaitForSeconds(0.3f);

            // a breakdown starts: the cough is asked for, on this machine, through the hook
            Assert.IsTrue(generator.GetComponent<BreakdownNet>().HostForce(BreakdownType.Sputter));
            yield return WaitForConditionOrTimeOut(() => _requested.Contains(SoundId.BreakdownCough));
            AssertOnTimeout("the sputter's cough was never requested");

            // a cable past the smoke heat creaks
            cable.HostDevPinHeat(95f);
            yield return WaitForConditionOrTimeOut(() => _requested.Contains(SoundId.CableCreak));
            AssertOnTimeout("the smoking cable's creak was never requested");
            cable.HostDevPinHeat(-1f);

            // spam: every cue, many times, in a few frames
            AudioManager audio = AudioManager.Instance;
            int max = audio.Limiter.MaxVoices, played = 0;
            for (int frame = 0; frame < 5; frame++)
            {
                foreach (SoundId id in System.Enum.GetValues(typeof(SoundId)))
                {
                    SoundCue cue = audio.Library.Get(id);
                    if (cue == null || cue.Loop) { continue; }
                    for (int i = 0; i < 4; i++) { if (audio.Play(id, new Vector3(i, 1f, frame))) { played++; } }
                    Assert.LessOrEqual(audio.ActiveVoices, max);
                    Assert.LessOrEqual(audio.PlayingSources, max);
                }
                yield return null;
            }
            Assert.Greater(played, max, "more sounds were asked for than there are voices");
            Assert.Greater(audio.Limiter.Stolen, 0, "voices were taken over");
            Assert.Greater(audio.Limiter.Throttled, 0, "repeats inside a cue's interval were dropped");
            Assert.AreEqual(max, AudioTuning.Instance.MaxVoices);
        }
    }
}
#endif

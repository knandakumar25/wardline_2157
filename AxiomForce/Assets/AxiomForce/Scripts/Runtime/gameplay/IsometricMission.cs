#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Non-platforming isometric Mission 1 variant (<c>isometric_operative</c> showcase):
    /// spawns <see cref="IsometricOperative"/>, beacon/blade/extraction objectives, optional fragments, and sweep beam.
    /// </summary>
    public sealed class IsometricMission : MonoBehaviour
    {
        public IsometricOperative Player { get; private set; } = null!;
        public bool BeaconNeutralized { get; private set; }
        public bool DataBladeRecovered { get; private set; }
        public bool MissionComplete { get; private set; }
        public int MemoryFragmentsFound { get; private set; }
        public string CurrentObjective { get; private set; } = "Infiltrate the Eternal Zen Dojo";
        public bool IsPaused { get; private set; }

        private IsometricLevelObjective _beacon = null!;
        private IsometricLevelObjective _dataBlade = null!;
        private IsometricLevelObjective _extraction = null!;
        private IsometricSweepBeam _sweepBeam = null!;
        private readonly List<IsometricLevelObjective> _memoryFragments = new();
        private bool _built;

        /// <summary>Builds the isometric variant and starts its side-operation cue.</summary>
        private void Awake()
        {
            EnsureBuilt();
            WardlineScore.Play(WardlineScore.SideOperation, this);
        }

        /// <summary>Releases this operation’s music when its scene unloads.</summary>
        private void OnDestroy() => WardlineScore.Release(this);

        /// <summary>Allows the gameplay pause action before extraction.</summary>
        private void Update()
        {
            if (!MissionComplete) FrontEndHost.TryOpenGameplayPause();
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var playerGo = new GameObject("IsometricOperative");
            playerGo.transform.SetParent(transform, false);
            Player = playerGo.AddComponent<IsometricOperative>();
            Player.Position = new Vector2(520f, 1160f);

            _beacon = CreateObjective("Beacon", new Vector2(1800f, 800f));
            _beacon.Triggered += _ =>
            {
                BeaconNeutralized = true;
                CurrentObjective = "Recover the Data-Blade";
            };

            _dataBlade = CreateObjective("DataBlade", new Vector2(3100f, 760f));
            _dataBlade.Triggered += _ =>
            {
                if (!BeaconNeutralized) return;
                DataBladeRecovered = true;
                CurrentObjective = "Reach Extraction";
            };

            _extraction = CreateObjective("Extraction", new Vector2(4300f, 920f));
            _extraction.Triggered += _ =>
            {
                if (!BeaconNeutralized || !DataBladeRecovered) return;
                MissionComplete = true;
                WardlineScore.Play(WardlineScore.Results, this);
                CurrentObjective = "Mission Complete";
            };

            for (int i = 0; i < 3; i++)
            {
                var frag = CreateObjective($"MemoryFragment_{i + 1}", new Vector2(1100f + i * 950f, 520f));
                frag.Triggered += _ => MemoryFragmentsFound++;
                _memoryFragments.Add(frag);
            }

            var beamGo = new GameObject("SweepBeam");
            beamGo.transform.SetParent(transform, false);
            beamGo.transform.localPosition = AxiomForce.Parity.PixelSpace.ToUnity(new Vector2(2400f, 800f));
            _sweepBeam = beamGo.AddComponent<IsometricSweepBeam>();
        }

        private IsometricLevelObjective CreateObjective(string name, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var obj = go.AddComponent<IsometricLevelObjective>();
            obj.ObjectiveId = name;
            obj.Position = pos;
            return obj;
        }
    }
}

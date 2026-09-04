using System;
using System.Collections.Generic;
using UnityEngine;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingRunController : MonoBehaviour
    {
        [SerializeField] private FishingRunConfig config;
        [SerializeField] private FishingHookMotor hookMotor;
        [SerializeField] private Transform surfaceAnchor;
        [SerializeField] private Transform catchAnchor;

        private bool isPrepared;
        private float surfaceY;
        private readonly List<FishingCollectible> caughtItems = new List<FishingCollectible>();

        public event Action<FishingPhase> PhaseChanged;
        public event Action CatchChanged;
        public event Action<FishingReelReason> ReelRequested;
        public event Action SurfaceLaunchRequested;
        public event Action<int> RunCashChanged;

        public FishingRunConfig Config => config;
        public FishingPhase Phase { get; private set; } = FishingPhase.PreDive;
        public int CatchCount { get; private set; }
        public int SoftHazardCount { get; private set; }
        public int RunCash { get; private set; }
        public int TotalCash { get; private set; }
        public bool LineDamaged { get; private set; }
        public FishingReelReason ReelReason { get; private set; }
        public IReadOnlyList<FishingCollectible> CaughtItems => caughtItems;
        public float TotalCaughtWeight
        {
            get
            {
                float totalWeight = 0f;
                for (int i = 0; i < caughtItems.Count; i++)
                {
                    if (caughtItems[i] != null)
                    {
                        totalWeight += caughtItems[i].Weight;
                    }
                }

                return totalWeight;
            }
        }
        public Vector2 HookPosition => hookMotor == null ? Vector2.zero : hookMotor.Body.position;
        public float CurrentDepth => hookMotor == null ? 0f : Mathf.Max(0f, surfaceY - hookMotor.Body.position.y);
        public float SurfaceY => surfaceY;
        public bool CanCast => isPrepared && Phase == FishingPhase.PreDive;

        private void Update()
        {
            if (Phase == FishingPhase.Descending)
            {
                if (CurrentDepth < config.MaxLineDepth)
                {
                    return;
                }

                hookMotor.ClampToDepth(surfaceY, config.MaxLineDepth);
                BeginReeling(FishingReelReason.MaxDepth);
                return;
            }

            if (Phase == FishingPhase.Reeling && hookMotor.HasReachedReelTarget)
            {
                hookMotor.CompleteReel();
                Phase = FishingPhase.SurfaceLaunch;
                PhaseChanged?.Invoke(Phase);
                SurfaceLaunchRequested?.Invoke();
            }
        }

        private void Awake()
        {
            if (HasDependencies())
            {
                PrepareRun();
            }
        }

        private void Start()
        {
            if (isPrepared)
            {
                return;
            }

            if (!HasDependencies())
            {
                Debug.LogError("FishingRunController requires a config, hook motor, and surface anchor.", this);
                enabled = false;
                return;
            }

            PrepareRun();
        }

        public void Configure(
            FishingRunConfig runConfig,
            FishingHookMotor motor,
            Transform anchor,
            Transform itemAnchor = null)
        {
            config = runConfig;
            hookMotor = motor;
            surfaceAnchor = anchor;
            catchAnchor = itemAnchor != null ? itemAnchor : motor != null ? motor.transform : null;

            if (HasDependencies())
            {
                PrepareRun();
            }
        }

        public void PrepareRun()
        {
            if (!HasDependencies())
            {
                throw new InvalidOperationException("Cannot prepare a fishing run without all Phase 1 dependencies.");
            }

            surfaceY = surfaceAnchor.position.y;
            for (int i = 0; i < caughtItems.Count; i++)
            {
                if (caughtItems[i] != null)
                {
                    caughtItems[i].ResetCollection();
                }
            }

            caughtItems.Clear();
            CatchCount = 0;
            SoftHazardCount = 0;
            RunCash = 0;
            LineDamaged = false;
            ReelReason = FishingReelReason.None;
            Phase = FishingPhase.PreDive;
            hookMotor.SetHorizontalLimit(config.HorizontalLimit);
            hookMotor.HoldAtSurface(surfaceAnchor.position);
            isPrepared = true;
            CatchChanged?.Invoke();
            RunCashChanged?.Invoke(RunCash);
            PhaseChanged?.Invoke(Phase);
        }

        public bool TryCast()
        {
            if (!CanCast)
            {
                return false;
            }

            Phase = FishingPhase.Descending;
            hookMotor.BeginDescent(config.LineSpeed, config.HorizontalSpeed);
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        public bool SetSteering(float input)
        {
            if (Phase != FishingPhase.Descending)
            {
                hookMotor?.SetSteering(0f);
                return false;
            }

            hookMotor.SetSteering(input);
            return true;
        }

        public bool TryCollect(FishingCollectible collectible)
        {
            if (Phase != FishingPhase.Descending || collectible == null || collectible.IsCaught)
            {
                return false;
            }

            if (collectible.Kind == FishingCollectibleKind.Fish && CatchCount >= config.HookCapacity)
            {
                return false;
            }

            Transform attachment = catchAnchor != null ? catchAnchor : hookMotor.transform;
            if (!collectible.TryAttach(attachment, caughtItems.Count, config))
            {
                return false;
            }

            caughtItems.Add(collectible);
            if (collectible.Kind == FishingCollectibleKind.Fish)
            {
                CatchCount++;
            }
            else
            {
                SoftHazardCount++;
            }

            CatchChanged?.Invoke();
            return true;
        }

        public bool HitHardObstacle(FishingHardObstacle obstacle)
        {
            if (Phase != FishingPhase.Descending || obstacle == null)
            {
                return false;
            }

            LineDamaged = true;
            return BeginReeling(FishingReelReason.HardObstacle);
        }

        private bool BeginReeling(FishingReelReason reason)
        {
            if (Phase != FishingPhase.Descending)
            {
                return false;
            }

            ReelReason = reason;
            hookMotor.BeginReel(config.ReelSpeed, surfaceY);
            for (int i = 0; i < caughtItems.Count; i++)
            {
                caughtItems[i]?.BeginReelPresentation();
            }
            Phase = FishingPhase.Reeling;
            PhaseChanged?.Invoke(Phase);
            ReelRequested?.Invoke(reason);
            return true;
        }

        private bool HasDependencies()
        {
            return config != null && hookMotor != null && surfaceAnchor != null;
        }

        public bool EnterAirborneShootout()
        {
            if (Phase != FishingPhase.SurfaceLaunch)
            {
                return false;
            }

            Phase = FishingPhase.AirborneShootout;
            PhaseChanged?.Invoke(Phase);
            return true;
        }

        public void ApplyShootoutCash(int amount)
        {
            RunCash += amount;
            TotalCash += amount;
            RunCashChanged?.Invoke(RunCash);
        }
    }
}

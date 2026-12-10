using UnityEngine;

namespace FWF.RoadBack
{
    public enum BatteryStepResult
    {
        Progress,
        Completed,
        ShortCircuit
    }

    public enum BoltTickResult
    {
        Working,
        BoltFreed,
        AllBoltsFreed,
        WrenchSlipped
    }

    /// <summary>
    /// Loop 2 Jeep parts mini-game logic:
    /// 1) Battery polarity terminal wiring: Red (+) -> Black (-) -> Isolator ON. Wrong order/crossing arcs!
    /// 2) Cab radio 3-bolt extraction: loosen 3 rusted bolts without over-torquing into the red slip zone.
    /// </summary>
    public sealed class JeepBatteryWiringLogic
    {
        public bool RedPositiveConnected { get; private set; }
        public bool BlackNegativeConnected { get; private set; }
        public bool IsolatorOn { get; private set; }
        public bool Completed => RedPositiveConnected && BlackNegativeConnected && IsolatorOn;
        public int ShortCount { get; private set; }

        public BatteryStepResult ConnectRedToPositive()
        {
            if (Completed || RedPositiveConnected) return BatteryStepResult.Progress;
            if (BlackNegativeConnected || IsolatorOn) return TripShort();
            RedPositiveConnected = true;
            return BatteryStepResult.Progress;
        }

        public BatteryStepResult ConnectRedToNegative() => TripShort();

        public BatteryStepResult ConnectBlackToNegative()
        {
            if (Completed || BlackNegativeConnected) return BatteryStepResult.Progress;
            if (!RedPositiveConnected || IsolatorOn) return TripShort();
            BlackNegativeConnected = true;
            return BatteryStepResult.Progress;
        }

        public BatteryStepResult ConnectBlackToPositive() => TripShort();

        public BatteryStepResult ThrowIsolator()
        {
            if (Completed) return BatteryStepResult.Completed;
            if (!RedPositiveConnected || !BlackNegativeConnected) return TripShort();
            IsolatorOn = true;
            return BatteryStepResult.Completed;
        }

        private BatteryStepResult TripShort()
        {
            ShortCount++;
            RedPositiveConnected = false;
            BlackNegativeConnected = false;
            IsolatorOn = false;
            return BatteryStepResult.ShortCircuit;
        }
    }

    public sealed class JeepRadioBoltsLogic
    {
        public const int BoltCount = 3;

        private readonly float[] progress = new float[BoltCount];
        public int ActiveBolt { get; private set; }
        public float Torque { get; private set; }
        public int SlipCount { get; private set; }

        public float ProgressAt(int index) => index >= 0 && index < BoltCount ? progress[index] : 0f;
        public bool IsBoltFreed(int index) => ProgressAt(index) >= 1f;
        public bool AllFreed => progress[0] >= 1f && progress[1] >= 1f && progress[2] >= 1f;

        public void SelectBolt(int index)
        {
            if (index >= 0 && index < BoltCount && !IsBoltFreed(index))
            {
                ActiveBolt = index;
                Torque = 0f;
            }
        }

        public BoltTickResult Tick(bool turning, float deltaTime)
        {
            if (AllFreed || deltaTime <= 0f) return BoltTickResult.AllBoltsFreed;

            if (turning)
            {
                progress[ActiveBolt] = Mathf.Clamp01(progress[ActiveBolt] + 0.46f * deltaTime);
                Torque = Mathf.Clamp01(Torque + 0.55f * deltaTime);
                if (Torque >= 1f)
                {
                    SlipCount++;
                    progress[ActiveBolt] = Mathf.Max(0f, progress[ActiveBolt] - 0.24f);
                    Torque = 0.22f;
                    return BoltTickResult.WrenchSlipped;
                }
                if (progress[ActiveBolt] >= 1f)
                {
                    Torque = 0f;
                    for (int i = 0; i < BoltCount; i++)
                    {
                        if (!IsBoltFreed(i))
                        {
                            ActiveBolt = i;
                            return BoltTickResult.BoltFreed;
                        }
                    }
                    return BoltTickResult.AllBoltsFreed;
                }
            }
            else
            {
                Torque = Mathf.Max(0f, Torque - 0.88f * deltaTime);
            }

            return BoltTickResult.Working;
        }
    }
}

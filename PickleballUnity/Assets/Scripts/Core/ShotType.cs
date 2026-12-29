using UnityEngine;

namespace PickleballGame.Core
{
    public enum ShotType
    {
        None = 0,
        Drive = 1,
        Dink = 2,
        Slice = 3,
        Lob = 4,
        Serve = 5,
    }

    public enum GameMode
    {
        VsBotEasy = 0,
        VsBotMedium = 1,
        VsBotHard = 2,
        Local2P = 3,
    }

    public enum MatchState
    {
        MainMenu = 0,
        PreServe = 1,
        Rally = 2,
        PointOver = 3,
        MatchOver = 4,
    }

    public struct ShotProfile
    {
        public Color Color;
        public float MinFlightTime;
        public float MaxFlightTime;
        public float MinNetClearance;
        public float ApexBoost;
        public float BounceRestitution;
        public float BounceSpeedMult;
        public float DragFactor;
        public string Label;

        public static ShotProfile Get(ShotType shot)
        {
            switch (shot)
            {
                case ShotType.Drive:
                    return new ShotProfile
                    {
                        Color = new Color(1.00f, 0.24f, 0.28f),
                        MinFlightTime = 0.56f,
                        MaxFlightTime = 0.86f,
                        MinNetClearance = 0.26f,
                        ApexBoost = 0.35f,
                        BounceRestitution = 0.68f,
                        BounceSpeedMult = 0.88f,
                        DragFactor = 0.10f,
                        Label = "DRIVE"
                    };
                case ShotType.Dink:
                    return new ShotProfile
                    {
                        Color = new Color(0.16f, 0.90f, 0.45f),
                        MinFlightTime = 0.72f,
                        MaxFlightTime = 1.05f,
                        MinNetClearance = 0.22f,
                        ApexBoost = 0.42f,
                        BounceRestitution = 0.46f,
                        BounceSpeedMult = 0.52f,
                        DragFactor = 0.14f,
                        Label = "DINK"
                    };
                case ShotType.Slice:
                    return new ShotProfile
                    {
                        Color = new Color(0.12f, 0.78f, 1.00f),
                        MinFlightTime = 0.78f,
                        MaxFlightTime = 1.12f,
                        MinNetClearance = 0.22f,
                        ApexBoost = 0.48f,
                        BounceRestitution = 0.40f,
                        BounceSpeedMult = 0.62f,
                        DragFactor = 0.16f,
                        Label = "SLICE"
                    };
                case ShotType.Lob:
                    return new ShotProfile
                    {
                        Color = new Color(1.00f, 0.84f, 0.08f),
                        MinFlightTime = 1.25f,
                        MaxFlightTime = 1.65f,
                        MinNetClearance = 2.10f,
                        ApexBoost = 2.85f,
                        BounceRestitution = 0.64f,
                        BounceSpeedMult = 0.65f,
                        DragFactor = 0.12f,
                        Label = "LOB"
                    };
                case ShotType.Serve:
                    return new ShotProfile
                    {
                        Color = new Color(0.84f, 1.00f, 0.14f),
                        MinFlightTime = 0.95f,
                        MaxFlightTime = 1.25f,
                        MinNetClearance = 0.52f,
                        ApexBoost = 0.95f,
                        BounceRestitution = 0.60f,
                        BounceSpeedMult = 0.78f,
                        DragFactor = 0.10f,
                        Label = "SERVE"
                    };
                default:
                    return new ShotProfile
                    {
                        Color = new Color(0.84f, 1.00f, 0.14f),
                        MinFlightTime = 0.80f,
                        MaxFlightTime = 1.10f,
                        MinNetClearance = 0.35f,
                        ApexBoost = 0.50f,
                        BounceRestitution = 0.58f,
                        BounceSpeedMult = 0.75f,
                        DragFactor = 0.12f,
                        Label = "READY"
                    };
            }
        }
    }
}

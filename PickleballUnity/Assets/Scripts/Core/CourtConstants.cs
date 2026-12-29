using UnityEngine;

namespace PickleballGame.Core
{
    /// <summary>
    /// Official USA Pickleball dimensions (meters) aligned with Unity Y-up,
    /// court length along Z (P1 on -Z, P2/Bot on +Z), width along X.
    /// </summary>
    public static class CourtConstants
    {
        public const float CourtWidth = 6.096f;       // 20 ft
        public const float CourtLength = 13.4112f;    // 44 ft
        public const float HalfWidth = 3.048f;        // 10 ft
        public const float HalfLength = 6.7056f;      // 22 ft
        public const float KitchenDepth = 2.1336f;    // 7 ft from net
        public const float NetHalfWidth = 3.3528f;    // 22 ft total posts
        public const float NetCenterHeight = 0.8636f; // 34 in
        public const float NetPostHeight = 0.9144f;   // 36 in
        public const float LineWidth = 0.0508f;       // 2 in

        public const float BallRadius = 0.052f;       // Slightly stylized for readability
        public const float PlayableMaxX = 4.65f;
        public const float PlayableMaxZ = 8.45f;
        public const float MinDistFromNet = 0.42f;
        public const float ServeStartZOffset = 0.35f; // Just behind baseline

        public static float GetNetHeightAtX(float x)
        {
            float t = Mathf.Clamp(x / NetHalfWidth, -1f, 1f);
            return NetCenterHeight + (NetPostHeight - NetCenterHeight) * (t * t);
        }

        public static bool IsInCourt(Vector3 pos, float tolerance = 0.04f)
        {
            return Mathf.Abs(pos.x) <= HalfWidth + tolerance
                && Mathf.Abs(pos.z) <= HalfLength + tolerance;
        }

        public static bool IsInKitchen(Vector3 pos, float tolerance = 0.0f)
        {
            return Mathf.Abs(pos.x) <= HalfWidth + 0.05f
                && Mathf.Abs(pos.z) <= KitchenDepth + tolerance;
        }

        /// <summary>
        /// Checks whether a serve landing point lies in the diagonal service box
        /// (excluding the Non-Volley Zone / Kitchen).
        /// sideIndex: 0 = P1 (-Z), 1 = P2 (+Z).
        /// serverRightSide: true when server has an even score (standing on their own right side).
        /// For P1 (-Z facing +Z), P1's right is +X, so diagonal target is P2's right (-X) on +Z.
        /// For P2 (+Z facing -Z), P2's right is -X, so diagonal target is P1's right (+X) on -Z.
        /// </summary>
        public static bool IsInDiagonalServiceBox(Vector3 pos, int serverIndex, bool serverRightSide, float tolerance = 0.08f)
        {
            float targetSideSign = serverIndex == 0 ? 1f : -1f;
            if (pos.z * targetSideSign < KitchenDepth - tolerance) return false;
            if (Mathf.Abs(pos.z) > HalfLength + tolerance) return false;
            if (Mathf.Abs(pos.x) > HalfWidth + tolerance) return false;

            float expectedTargetXSign;
            if (serverIndex == 0)
                expectedTargetXSign = serverRightSide ? -1f : 1f;
            else
                expectedTargetXSign = serverRightSide ? 1f : -1f;

            return pos.x * expectedTargetXSign >= -tolerance;
        }

        public static Vector3 ClampTargetToOpponentCourt(Vector3 target, int hitterIndex)
        {
            float oppSign = hitterIndex == 0 ? 1f : -1f;
            float x = Mathf.Clamp(target.x, -HalfWidth + 0.15f, HalfWidth - 0.15f);
            float zAbs = Mathf.Clamp(Mathf.Abs(target.z), 0.70f, HalfLength - 0.15f);
            return new Vector3(x, 0f, oppSign * zAbs);
        }

        public static Vector3 ClampTargetToServiceBox(Vector3 target, int serverIndex, bool serverRightSide)
        {
            float oppSign = serverIndex == 0 ? 1f : -1f;
            float xSign = serverIndex == 0
                ? (serverRightSide ? -1f : 1f)
                : (serverRightSide ? 1f : -1f);

            float xMin = xSign > 0f ? 0.25f : -HalfWidth + 0.20f;
            float xMax = xSign > 0f ? HalfWidth - 0.20f : -0.25f;
            float x = Mathf.Clamp(target.x, xMin, xMax);
            float zAbs = Mathf.Clamp(Mathf.Abs(target.z), KitchenDepth + 0.35f, HalfLength - 0.20f);
            return new Vector3(x, 0f, oppSign * zAbs);
        }

        public static Vector3 GetServeStandPosition(int serverIndex, bool serverRightSide)
        {
            float zSign = serverIndex == 0 ? -1f : 1f;
            float xSign = serverIndex == 0
                ? (serverRightSide ? 1f : -1f)
                : (serverRightSide ? -1f : 1f);
            return new Vector3(xSign * 1.45f, 0f, zSign * (HalfLength + ServeStartZOffset));
        }

        public static Vector3 GetReceiveStandPosition(int receiverIndex, bool serverRightSide)
        {
            float zSign = receiverIndex == 0 ? -1f : 1f;
            float xSign = receiverIndex == 1
                ? (serverRightSide ? -1f : 1f)
                : (serverRightSide ? 1f : -1f);
            return new Vector3(xSign * 1.50f, 0f, zSign * (HalfLength + 0.10f));
        }
    }
}

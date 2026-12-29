using UnityEngine;
using PickleballGame.Gameplay;

namespace PickleballGame.Feel
{
    /// <summary>
    /// Broadcast Matchpoint camera behind Player 1 framed so BOTH baseline P1
    /// and far-court P2 are visible head-to-toe, with subtle tracking & micro-shake.
    /// </summary>
    public class MatchpointCameraRig : MonoBehaviour
    {
        public Vector3 BasePosition = new Vector3(0f, 5.15f, -13.15f);
        public Vector3 BaseLookAt = new Vector3(0f, 0.65f, 0.35f);
        public float SmoothSpeed = 4.5f;

        [SerializeField] private PickleballBallController ball;
        [SerializeField] private PickleballRulesManager rules;
        private float _shakeIntensity;

        private void Awake()
        {
            if (ball == null) ball = FindFirstObjectByType<PickleballBallController>();
            if (rules == null) rules = FindFirstObjectByType<PickleballRulesManager>();
        }

        public void Initialize(PickleballBallController ballRef, PickleballRulesManager rulesRef)
        {
            ball = ballRef;
            rules = rulesRef;
            transform.position = BasePosition;
            transform.LookAt(BaseLookAt);
        }

        public void AddShake(float amount)
        {
            _shakeIntensity = Mathf.Clamp(_shakeIntensity + amount, 0f, 0.32f);
        }

        private void LateUpdate()
        {
            float trackX = 0f;
            float zoomZ = 0f;
            float lookX = 0f;

            if (ball != null && rules != null && rules.State == Core.MatchState.Rally)
            {
                trackX = Mathf.Clamp(ball.transform.position.x * 0.22f, -0.75f, 0.75f);
                lookX = Mathf.Clamp(ball.transform.position.x * 0.14f, -0.55f, 0.55f);
                if (Mathf.Abs(ball.transform.position.z) < 3.0f)
                {
                    zoomZ = 0.75f;
                }
            }

            Vector3 desiredPos = BasePosition + new Vector3(trackX, 0f, zoomZ);
            transform.position = Vector3.Lerp(transform.position, desiredPos, SmoothSpeed * Time.unscaledDeltaTime);

            Vector3 lookTarget = BaseLookAt + new Vector3(lookX, 0f, 0f);
            Quaternion targetRot = Quaternion.LookRotation(lookTarget - transform.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, SmoothSpeed * Time.unscaledDeltaTime);

            if (_shakeIntensity > 0.001f)
            {
                transform.position += Random.insideUnitSphere * _shakeIntensity;
                _shakeIntensity = Mathf.Lerp(_shakeIntensity, 0f, 14f * Time.unscaledDeltaTime);
            }
        }
    }
}

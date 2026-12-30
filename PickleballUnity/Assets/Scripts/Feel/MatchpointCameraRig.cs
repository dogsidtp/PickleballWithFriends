using UnityEngine;
using PickleballGame.Gameplay;

namespace PickleballGame.Feel
{
    /// <summary>
    /// Broadcast Matchpoint camera behind Player 1 framed so BOTH baseline P1
    /// and far-court P2 are visible head-to-toe, with subtle tracking & micro-shake.
    /// </summary>
    [DefaultExecutionOrder(500)]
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

        LocalSplitView splitView;
        private void Start()
        {
            if(rules) gameObject.AddComponent<MatchReplay>().Bind(rules);
            var arena=gameObject.AddComponent<ArenaStyle>();
            arena.Setup();
            splitView=new LocalSplitView(GetComponent<Camera>(),rules,arena);
            if(ball && ball.TryGetComponent<TrailRenderer>(out var trail)) trail.time=.085f;
        }

        public Vector3 Eye => BasePosition + new Vector3(0,.18f,-1.25f);
#if UNITY_EDITOR
        public static void FrameDrive(Camera cam,int side,Vector3 player,float x)
        {
            LocalSplitView.Frame(cam,side,player,x,41.5f,8f/9,Vector3.zero,false,
                Mathf.InverseLerp(6.3f,2.8f,Mathf.Abs(player.z)));
        }
#endif
        public Vector3 Focus => BaseLookAt - Vector3.up*.38f;
        private Vector3 framing, rate;
        private float phase;
        private void LateUpdate()
        {
            if (!rules || !ball) return;
            if (rules.Replay) rules.Replay.Present();
            float dt = rules.IsPaused ? 0 : Mathf.Min(.05f, Time.unscaledDeltaTime);
            phase += dt*93;
            Vector3 kick = new Vector3(Mathf.Sin(phase),Mathf.Cos(.78f*phase),0)*Mathf.Min(.042f,_shakeIntensity);
            _shakeIntensity *= Mathf.Exp(-23*dt);
            if(splitView.Present(dt,kick) || rules.IsPaused) return;
            if (rules.Replay && rules.Replay.Playing)
            {
                framing = new Vector3(-1.45f,-.4f,-.35f);
                rate = Vector3.zero;
                transform.position = Eye + framing;
                transform.LookAt(Focus);
                return;
            }
            Vector3 target = Vector3.zero;
            if (rules.State == Core.MatchState.Rally)
            {
                var near = rules.Player1.transform.position;
                var far = rules.Player2.transform.position;
                float push = Mathf.InverseLerp(5.6f, 2.7f, Mathf.Max(-near.z,far.z));
                float center = .38f * near.x + .22f * far.x + .4f * Mathf.Clamp(ball.transform.position.x,-3.5f,3.5f);
                target = new Vector3(Mathf.Clamp(.28f*center,-.84f,.84f),-.32f*push,1.6f*push);
            }
            framing = Vector3.SmoothDamp(framing,target,ref rate,1.35f/Mathf.Max(1,SmoothSpeed),4,dt);
            Vector3 eye = Eye + framing;
            Vector3 aim = Focus + Vector3.right * (.68f*framing.x);
            transform.SetPositionAndRotation(eye+kick,Quaternion.LookRotation(aim-eye));
        }
    }
}

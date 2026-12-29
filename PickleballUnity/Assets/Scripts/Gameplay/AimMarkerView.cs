using UnityEngine;

namespace PickleballGame.Gameplay
{
    /// <summary>
    /// Procedural Matchpoint-style glowing target ring on opponent's court
    /// plus landing shadow indicator for incoming balls.
    /// Builds its meshes & instanced materials at runtime in Awake() so they
    /// survive Play Mode domain reloads and standalone builds.
    /// </summary>
    public class AimMarkerView : MonoBehaviour
    {
        [SerializeField] private Material ringMaterialAsset;
        [SerializeField] private Color defaultColor = Color.yellow;
        [SerializeField] private float outerRadius = 0.44f;
        [SerializeField] private float innerRadius = 0.16f;
        [SerializeField] private float ringWidth = 0.06f;

        private MeshRenderer _outerRenderer;
        private MeshRenderer _innerRenderer;
        private Material _outerMat;
        private Material _innerMat;
        private Transform _outerTransform;
        private Transform _innerTransform;
        private float _charge01;
        private bool _built;

        public void Configure(Material matAsset, Color color, float outerR = 0.44f, float innerR = 0.16f, float width = 0.06f)
        {
            ringMaterialAsset = matAsset;
            defaultColor = color;
            outerRadius = outerR;
            innerRadius = innerR;
            ringWidth = width;
        }

        private void Awake()
        {
            BuildVisuals();
        }

        private void BuildVisuals()
        {
            if (_built) return;
            _built = true;

            Shader shader = ringMaterialAsset != null ? ringMaterialAsset.shader : Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;

            var outerGo = new GameObject("OuterRing");
            outerGo.transform.SetParent(transform, false);
            outerGo.AddComponent<MeshFilter>().sharedMesh = BuildRingMesh(outerRadius - ringWidth, outerRadius, 40);
            _outerRenderer = outerGo.AddComponent<MeshRenderer>();
            _outerMat = ringMaterialAsset != null ? new Material(ringMaterialAsset) : new Material(shader);
            SetMaterialColor(_outerMat, defaultColor);
            _outerRenderer.sharedMaterial = _outerMat;
            _outerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _outerRenderer.receiveShadows = false;
            _outerTransform = outerGo.transform;

            var innerGo = new GameObject("InnerDot");
            innerGo.transform.SetParent(transform, false);
            innerGo.AddComponent<MeshFilter>().sharedMesh = BuildDiscMesh(innerRadius, 28);
            _innerRenderer = innerGo.AddComponent<MeshRenderer>();
            _innerMat = ringMaterialAsset != null ? new Material(ringMaterialAsset) : new Material(shader);
            SetMaterialColor(_innerMat, new Color(defaultColor.r, defaultColor.g, defaultColor.b, 0.72f));
            _innerRenderer.sharedMaterial = _innerMat;
            _innerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _innerRenderer.receiveShadows = false;
            _innerTransform = innerGo.transform;

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (!_built) BuildVisuals();
            if (_outerTransform != null) _outerTransform.gameObject.SetActive(visible);
            if (_innerTransform != null) _innerTransform.gameObject.SetActive(visible);
        }

        public void UpdateMarker(Vector3 worldPos, Color color, float charge01)
        {
            if (!_built) BuildVisuals();
            transform.position = new Vector3(worldPos.x, 0.032f, worldPos.z);
            _charge01 = Mathf.Clamp01(charge01);

            if (_outerMat != null) SetMaterialColor(_outerMat, new Color(color.r, color.g, color.b, 0.96f));
            if (_innerMat != null) SetMaterialColor(_innerMat, new Color(color.r, color.g, color.b, 0.55f + 0.35f * _charge01));

            float scale = Mathf.Lerp(1.22f, 0.78f, _charge01);
            float pulse = 1f + Mathf.Sin(Time.time * 10f) * 0.045f;
            if (_outerTransform != null) _outerTransform.localScale = new Vector3(scale * pulse, 1f, scale * pulse);
            if (_innerTransform != null) _innerTransform.localScale = new Vector3(Mathf.Lerp(0.65f, 1.15f, _charge01), 1f, Mathf.Lerp(0.65f, 1.15f, _charge01));
        }

        private static void SetMaterialColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static Mesh BuildRingMesh(float rIn, float rOut, int segs)
        {
            var mesh = new Mesh { name = "AimRing" };
            var verts = new Vector3[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (Mathf.PI * 2f * i) / segs;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * rIn, 0f, s * rIn);
                verts[i * 2 + 1] = new Vector3(c * rOut, 0f, s * rOut);

                int next = (i + 1) % segs;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = next * 2 + 1;
                tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = next * 2;
                tris[t + 5] = next * 2 + 1;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh BuildDiscMesh(float radius, int segs)
        {
            var mesh = new Mesh { name = "AimDisc" };
            var verts = new Vector3[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            for (int i = 0; i < segs; i++)
            {
                float a = (Mathf.PI * 2f * i) / segs;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                int next = (i + 1) % segs + 1;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            return mesh;
        }

        private void OnDestroy()
        {
            if (_outerMat != null) Destroy(_outerMat);
            if (_innerMat != null) Destroy(_innerMat);
        }
    }
}

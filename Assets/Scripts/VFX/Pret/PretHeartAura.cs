using SDFcl.GamePlay.Interactable;
using UnityEngine;

// ออร่าดำรอบหัวใจเปรต — เส้นควันดำ + ควันดำลอยขึ้นเป็นวงกลมล้อมหัวใจ + ประกายม่วงเข้มจาง ๆ ให้มองเห็นตอนกลางคืน
// Interact เสร็จ (ท่าจบ) แล้วค่อย ๆ ดับ (ปิดได้)
// วางบนตัวแม่ของหัวใจ (Pret Heath) — หา Interactor / โมเดลหัวใจในลูกให้เอง
public class PretHeartAura : MonoBehaviour, IRestoreAfterLeverUsed
{
    [Tooltip("จุดกลางวง — เว้นว่าง = โคนของโมเดลหัวใจ (SkinnedMeshRenderer ในลูก)")]
    [SerializeField] private Transform _center;

    [Tooltip("เลื่อนจุดกลางวง (เมตร)")]
    [SerializeField] private Vector3 _offset = new Vector3(0f, 0.05f, 0f);

    [Tooltip("วัสดุเส้น / ประกาย (ShotParticle Shape 1)")]
    [SerializeField] private Material _strandMaterial;

    [Tooltip("วัสดุควัน (ShotParticle Shape 0) — ใช้ตัวที่ Near Fade ต่ำ ไม่งั้นเดินเข้าใกล้แล้วควันหาย")]
    [SerializeField] private Material _smokeMaterial;

    [Header("วง (เลือก Pret Heath จะเห็นเส้นม่วงบอกขนาดในหน้า Scene)")]
    [Tooltip("ติ๊ก = วัดขนาดหัวใจเอง วงขยายตามตัวหัวใจ และค่าอื่นทั้งหมดขยายตามขนาดหัวใจ\n" +
             "(ค่าในช่องอื่นคิดจากหัวใจสูง 2 เมตร)")]
    [SerializeField] private bool _fitToHeart = true;
    [Tooltip("ติ๊ก Fit: ขนาดวงเทียบกับความกว้างหัวใจ — 1 = เท่าตัวหัวใจ / 0.8 = เล็กกว่า / 1.3 = กว้างกว่า")]
    [SerializeField, Range(0.2f, 3f)] private float _ringScale = 1.1f;
    [Tooltip("ไม่ติ๊ก Fit: รัศมีวง (เมตร)")]
    [SerializeField, Min(0.1f)] private float _radius = 1.3f;
    [Tooltip("ค่อย ๆ หุบเข้าหากลางวงตอนลอยขึ้น (0 = ตรงขึ้น)")]
    [SerializeField, Min(0f)] private float _gather = 0.15f;

    [Header("เส้นออร่าดำ")]
    [SerializeField, Min(0f)] private float _strandRate = 36f;
    [SerializeField] private Vector2 _strandLife = new Vector2(1.4f, 2.2f);
    [SerializeField] private Vector2 _strandRise = new Vector2(0.8f, 1.4f);
    [SerializeField, Range(0.05f, 1f)] private float _strandLength = 0.5f;
    [SerializeField, Min(0.005f)] private float _strandWidth = 0.14f;
    [SerializeField, Min(0f)] private float _strandWave = 0.3f;
    [SerializeField] private Color _strandCore = new Color(0f, 0f, 0f, 1f);
    [SerializeField] private Color _strandEdge = new Color(0.08f, 0.01f, 0.1f, 0.85f);

    [Header("ควันดำ (0 = ไม่มี)")]
    [SerializeField, Min(0f)] private float _smokeRate = 14f;
    [SerializeField] private Vector2 _smokeSize = new Vector2(0.6f, 1.1f);
    [SerializeField] private Color _smokeColor = new Color(0.02f, 0.01f, 0.03f, 0.55f);

    [Header("ประกายม่วงเข้ม (0 = ไม่มี)")]
    [SerializeField, Min(0f)] private float _glowRate = 14f;
    [SerializeField] private Color _glowColor = new Color(0.5f, 0.05f, 0.6f, 0.8f);

    [Header("Interact เสร็จ (ท่าจบแล้ว)")]
    [Tooltip("Interact เสร็จแล้วออร่าค่อย ๆ ดับ")]
    [SerializeField] private bool _stopOnInteract = true;

    private const float ReferenceHeight = 2f;

    private Iinteractor _interactor;
    private ParticleSystem[] _systems = new ParticleSystem[0];
    private bool _interacting;
    private float _scale = 1f;
    private float _ringRadius;
    private bool _restoredOff;   // โหลดเซฟที่ดึงคันโยกไปแล้ว — ออร่าดับไว้เลย

    // LevelProgressSaveable: คันโยกของหัวใจนี้ถูกดึงไปแล้วในเซฟ → ดับออร่าทันที (ไม่ค่อย ๆ จาง)
    public void RestoreAfterLeverUsed(GameObject lever)
    {
        Iinteractor interactor = _interactor ?? GetComponentInChildren<Iinteractor>(true);
        if (!(interactor is Component c) || c == null || c.gameObject != lever)
            return;

        _restoredOff = true;
        StopNow();
    }

    private void StopNow()
    {
        foreach (ParticleSystem ps in _systems)
            if (ps != null)
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void Awake()
    {
        _interactor = GetComponentInChildren<Iinteractor>(true);

        // ไม่เป็นลูกของหัวใจ — กันสเกล/หมุนของตัวลูกทำให้วงเพี้ยน (หัวใจอยู่กับที่อยู่แล้ว)
        var root = new GameObject("Pret Heart Dark Aura").transform;
        root.SetParent(transform, false);
        root.SetPositionAndRotation(Measure() + _offset * _scale, Quaternion.identity);

        if (_smokeMaterial != null && _smokeRate > 0f)
            BuildSmoke(root);
        if (_strandMaterial != null)
        {
            BuildStrands(root);
            if (_glowRate > 0f)
                BuildGlow(root);
        }

        _systems = root.GetComponentsInChildren<ParticleSystem>();
        foreach (ParticleSystem ps in _systems)
            ps.Play(false);
        if (_restoredOff)
            StopNow();

        Debug.Log($"[PretHeartAura] สร้างออร่าที่ {root.position} รัศมี {_ringRadius:0.0} ม. ขยาย x{_scale:0.0} (ระบบ {_systems.Length})", this);
    }

    private void OnEnable()
    {
        if (_interactor == null)
            return;
        _interactor.OnInteract += HandleInteract;
        _interactor.OnEndInteract += HandleEndInteract;
    }

    private void OnDisable()
    {
        if (_interactor == null)
            return;
        _interactor.OnInteract -= HandleInteract;
        _interactor.OnEndInteract -= HandleEndInteract;
    }

    private void HandleInteract(GameObject rootPlayer) => _interacting = true;

    private void HandleEndInteract(GameObject rootPlayer)
    {
        if (!_interacting)
            return;
        _interacting = false;
        if (!_stopOnInteract)
            return;
        foreach (ParticleSystem ps in _systems)
            ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    // หาจุดกลางวง (โคนหัวใจ) + ขนาดวง / ตัวคูณขนาดจากโมเดลหัวใจ
    private Vector3 Measure()
    {
        Vector3 center = Measure(out _scale, out _ringRadius);
        return center;
    }

    private Vector3 Measure(out float scale, out float ringRadius)
    {
        scale = 1f;
        ringRadius = _radius;

        SkinnedMeshRenderer heart = GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (heart != null && _fitToHeart)
        {
            Bounds bounds = heart.bounds;
            scale = Mathf.Max(0.5f, bounds.size.y / ReferenceHeight);
            ringRadius = (bounds.extents.x + bounds.extents.z) * 0.5f * _ringScale;
        }

        if (_center != null)
            return _center.position;
        if (heart != null)
        {
            Bounds bounds = heart.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        Iinteractor interactor = _interactor ?? GetComponentInChildren<Iinteractor>(true);
        return interactor is Component component ? component.transform.position : transform.position;
    }

    // เส้นม่วงบอกขนาดออร่า: วงล่าง = จุดที่เส้นเกิด / วงบน = ความสูงที่เส้นลอยไปถึงโดยเฉลี่ย
    private void OnDrawGizmosSelected()
    {
        Vector3 center = Measure(out float scale, out float ringRadius) + _offset * scale;
        float life = (_strandLife.x + _strandLife.y) * 0.5f;
        float height = (_strandRise.x + _strandRise.y) * 0.5f * scale * life;
        float topRadius = Mathf.Max(0.1f, ringRadius - _gather * scale * life);

        Gizmos.color = new Color(0.7f, 0.2f, 1f, 1f);
        DrawCircle(center, ringRadius);
        Gizmos.color = new Color(0.7f, 0.2f, 1f, 0.5f);
        Vector3 top = center + Vector3.up * height;
        DrawCircle(top, topRadius);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Gizmos.DrawLine(center + dir * ringRadius, top + dir * topRadius);
        }
    }

    private static void DrawCircle(Vector3 center, float radius)
    {
        const int segments = 48;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }

    private Vector2 Scaled(Vector2 v) => v * _scale;

    // วงกลมแบนกับพื้นรอบหัวใจ ปล่อยจากขอบวง แล้วลอยขึ้น
    private void Ring(ParticleSystem ps, Vector2 rise)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = _ringRadius;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.MainModule main = ps.main;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(rise.x * _scale, rise.y * _scale);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.radial = -_gather * _scale;
    }

    private void BuildStrands(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Dark Strands", _strandMaterial, 1, _strandLife, Vector2.zero, Vector2.zero);
        TaniFxBuilder.Loop(ps, _strandRate * _scale);
        Ring(ps, _strandRise);

        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_strandCore, _strandEdge);
        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.2f, 0.55f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = _strandWave * _scale;
        noise.frequency = 0.8f / _scale;
        noise.scrollSpeed = 0.3f;
        noise.octaveCount = 1;
        noise.damping = true;

        ParticleSystem.TrailModule trails = ps.trails;
        trails.enabled = true;
        trails.mode = ParticleSystemTrailMode.PerParticle;
        trails.ratio = 1f;
        trails.lifetime = _strandLength;
        trails.minVertexDistance = 0.04f * _scale;
        trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
        trails.worldSpace = false;
        trails.dieWithParticles = true;
        trails.sizeAffectsWidth = false;
        trails.inheritParticleColor = true;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(_strandWidth * _scale, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.15f)));
        ps.GetComponent<ParticleSystemRenderer>().trailMaterial = _strandMaterial;
    }

    private void BuildSmoke(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Dark Smoke", _smokeMaterial, 1, new Vector2(1.6f, 2.4f), Vector2.zero, _smokeSize * Mathf.Sqrt(_scale));
        TaniFxBuilder.Loop(ps, _smokeRate * _scale);
        Ring(ps, new Vector2(0.35f, 0.7f));

        ParticleSystem.MainModule main = ps.main;
        main.startColor = _smokeColor;
        TaniFxBuilder.Grow(ps, 0.8f, 1.6f);
        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.25f, 0.5f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.2f * _scale;
        noise.frequency = 0.6f / _scale;
    }

    private void BuildGlow(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Purple Glints", _strandMaterial, 1, new Vector2(1f, 1.6f), Vector2.zero, Scaled(new Vector2(0.06f, 0.12f)));
        TaniFxBuilder.Loop(ps, _glowRate * _scale);
        Ring(ps, new Vector2(0.3f, 0.7f));

        ParticleSystem.MainModule main = ps.main;
        main.startColor = _glowColor;
        TaniFxBuilder.FadeInOut(ps, Color.white, new Color(0.4f, 0.2f, 0.5f, 1f), 0.15f, 0.5f);
    }
}

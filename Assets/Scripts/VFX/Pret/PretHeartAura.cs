using SDFcl.GamePlay.Interactable;
using UnityEngine;

// ออร่าดำรอบหัวใจเปรต — เส้นควันดำ + ควันดำลอยขึ้นเป็นวงกลมล้อมหัวใจ + ประกายม่วงเข้มจาง ๆ ให้มองเห็นตอนกลางคืน
// Interact เสร็จ (ท่าจบ) แล้วค่อย ๆ ดับ (ปิดได้)
// วางบนตัวแม่ของหัวใจ (Pret Heath) — หา Interactor / โมเดลหัวใจในลูกให้เอง
public class PretHeartAura : MonoBehaviour
{
    [Tooltip("จุดกลางวง — เว้นว่าง = โคนของโมเดลหัวใจ (SkinnedMeshRenderer ในลูก)")]
    [SerializeField] private Transform _center;

    [Tooltip("เลื่อนจุดกลางวง (เมตร)")]
    [SerializeField] private Vector3 _offset = new Vector3(0f, 0.05f, 0f);

    [Tooltip("วัสดุเส้น / ประกาย (ShotParticle Shape 1)")]
    [SerializeField] private Material _strandMaterial;

    [Tooltip("วัสดุควัน (ShotParticle Shape 0) — ใช้ตัวที่ Near Fade ต่ำ ไม่งั้นเดินเข้าใกล้แล้วควันหาย")]
    [SerializeField] private Material _smokeMaterial;

    [Header("วง")]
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

    private Iinteractor _interactor;
    private ParticleSystem[] _systems = new ParticleSystem[0];
    private bool _interacting;

    private void Awake()
    {
        _interactor = GetComponentInChildren<Iinteractor>(true);

        // ไม่เป็นลูกของหัวใจ — กันสเกล/หมุนของตัวลูกทำให้วงเพี้ยน (หัวใจอยู่กับที่อยู่แล้ว)
        var root = new GameObject("Pret Heart Dark Aura").transform;
        root.SetParent(transform, false);
        root.SetPositionAndRotation(CenterPosition() + _offset, Quaternion.identity);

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

        Debug.Log($"[PretHeartAura] สร้างออร่าที่ {root.position} (ระบบ {_systems.Length})", this);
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

    private Vector3 CenterPosition()
    {
        if (_center != null)
            return _center.position;

        SkinnedMeshRenderer heart = GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (heart != null)
        {
            Bounds bounds = heart.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        return _interactor is Component component ? component.transform.position : transform.position;
    }

    // วงกลมแบนกับพื้นรอบหัวใจ ปล่อยจากขอบวง แล้วลอยขึ้น
    private void Ring(ParticleSystem ps, Vector2 rise)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = _radius;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        ParticleSystem.MainModule main = ps.main;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.radial = -_gather;
    }

    private void BuildStrands(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Dark Strands", _strandMaterial, 1, _strandLife, Vector2.zero, Vector2.zero);
        TaniFxBuilder.Loop(ps, _strandRate);
        Ring(ps, _strandRise);

        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_strandCore, _strandEdge);
        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.2f, 0.55f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = _strandWave;
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.3f;
        noise.octaveCount = 1;
        noise.damping = true;

        ParticleSystem.TrailModule trails = ps.trails;
        trails.enabled = true;
        trails.mode = ParticleSystemTrailMode.PerParticle;
        trails.ratio = 1f;
        trails.lifetime = _strandLength;
        trails.minVertexDistance = 0.04f;
        trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
        trails.worldSpace = false;
        trails.dieWithParticles = true;
        trails.sizeAffectsWidth = false;
        trails.inheritParticleColor = true;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(_strandWidth, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.15f)));
        ps.GetComponent<ParticleSystemRenderer>().trailMaterial = _strandMaterial;
    }

    private void BuildSmoke(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Dark Smoke", _smokeMaterial, 1, new Vector2(1.6f, 2.4f), Vector2.zero, _smokeSize);
        TaniFxBuilder.Loop(ps, _smokeRate);
        Ring(ps, new Vector2(0.35f, 0.7f));

        ParticleSystem.MainModule main = ps.main;
        main.startColor = _smokeColor;
        TaniFxBuilder.Grow(ps, 0.8f, 2f);
        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.25f, 0.5f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.2f;
        noise.frequency = 0.6f;
    }

    private void BuildGlow(Transform root)
    {
        ParticleSystem ps = TaniFxBuilder.Create(root, "Purple Glints", _strandMaterial, 1, new Vector2(1f, 1.6f), Vector2.zero, new Vector2(0.06f, 0.12f));
        TaniFxBuilder.Loop(ps, _glowRate);
        Ring(ps, new Vector2(0.3f, 0.7f));

        ParticleSystem.MainModule main = ps.main;
        main.startColor = _glowColor;
        TaniFxBuilder.FadeInOut(ps, Color.white, new Color(0.4f, 0.2f, 0.5f, 1f), 0.15f, 0.5f);
    }
}

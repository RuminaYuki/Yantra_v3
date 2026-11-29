using UnityEngine;

// ดินแตกตอนตานีมุดลง / โผล่ขึ้น — GroundBurst ตัวลูก + วงฝุ่นเรียดพื้น + ควันดินจาง ๆ + ประกายสุริยุปราคา
// + แสงวาบที่พื้น + สั่นกล้อง (กองดินอยู่ใน TaniDirtMound)
// ชั้นที่เพิ่มสร้างจากโค้ดตอนเกิด วัสดุใช้ shader ShotParticle: ควัน = Shape 0 / ประกาย = Shape 1
public class TaniEruptionFX : MonoBehaviour
{
    [Header("ฝุ่น + เศษดิน (GroundBurst ตัวลูก)")]
    [SerializeField, Min(0.1f)] private float _burstScale = 1.5f;

    [Header("วงฝุ่นเรียดพื้น")]
    [Tooltip("วัสดุควัน (ShotParticle Shape 0)")]
    [SerializeField] private Material _smokeMaterial;
    [SerializeField, Min(0)] private int _ringCount = 24;
    [SerializeField] private Vector2 _ringSpeed = new Vector2(3.5f, 6f);
    [SerializeField] private Vector2 _ringSize = new Vector2(0.5f, 0.9f);
    [SerializeField] private Vector2 _ringLife = new Vector2(0.5f, 0.8f);
    [SerializeField] private Color _ringColor = new Color(0.42f, 0.32f, 0.24f, 0.55f);

    [Header("ควันดินลอยขึ้น")]
    [SerializeField, Min(0)] private int _plumeCount = 6;
    [SerializeField] private Vector2 _plumeSpeed = new Vector2(1f, 2.2f);
    [SerializeField] private Vector2 _plumeSize = new Vector2(0.8f, 1.5f);
    [SerializeField] private Vector2 _plumeLife = new Vector2(0.9f, 1.4f);
    [SerializeField] private Color _plumeColor = new Color(0.26f, 0.12f, 0.09f, 0.5f);

    [Header("ประกายไฟสุริยุปราคา")]
    [Tooltip("วัสดุประกาย (ShotParticle Shape 1)")]
    [SerializeField] private Material _emberMaterial;
    [SerializeField, Min(0)] private int _emberCount = 55;
    [SerializeField] private Vector2 _emberSpeed = new Vector2(4f, 10f);
    [SerializeField] private Vector2 _emberSize = new Vector2(0.05f, 0.14f);
    [SerializeField] private Vector2 _emberLife = new Vector2(0.9f, 1.8f);
    [SerializeField] private Color _emberHot = new Color(1f, 0.62f, 0.2f, 1f);
    [SerializeField] private Color _emberCool = new Color(0.85f, 0.1f, 0.04f, 1f);

    [Header("แสงวาบที่พื้น")]
    [SerializeField, Min(0f)] private float _flashSize = 4f;
    [SerializeField, Min(0.01f)] private float _flashLife = 0.3f;
    [SerializeField] private Color _flashColor = new Color(1f, 0.38f, 0.12f, 0.55f);

    [Header("สั่นกล้อง")]
    [SerializeField, Range(0f, 1f)] private float _shakeTrauma = 0.45f;

    [Tooltip("ไกลกว่านี้ (เมตร) ไม่สั่น / ยิ่งใกล้ยิ่งสั่นแรง")]
    [SerializeField, Min(1f)] private float _shakeRadius = 25f;

    private void Awake()
    {
        // เก็บก่อนสร้างชั้นอื่น — ตอนนี้ลูกยังมีแค่ GroundBurst
        ParticleSystem[] burst = GetComponentsInChildren<ParticleSystem>(true);

        if (_smokeMaterial != null)
        {
            BuildDustRing();
            BuildPlume();
        }
        if (_emberMaterial != null)
        {
            BuildEmbers();
            BuildGroundFlash();
        }

        // GroundBurst ตั้ง Scaling Mode = Local (ไม่สนสเกลตัวแม่) — เปลี่ยนเป็น Hierarchy ก่อนค่อยขยาย
        foreach (ParticleSystem ps in burst)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            ps.transform.localScale = Vector3.one * _burstScale;
        }

        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            ps.Play(false);
    }

    private void Start()
    {
        TaniFxBuilder.Shake(transform.position, _shakeTrauma, _shakeRadius);
    }

    private void BuildDustRing()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Dust Ring", _smokeMaterial, _ringCount, _ringLife, _ringSpeed, _ringSize);
        ParticleSystem.MainModule main = ps.main;
        main.startColor = _ringColor;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.6f;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.position = new Vector3(0f, 0.1f, 0f);

        TaniFxBuilder.Drag(ps, 4f);
        TaniFxBuilder.Grow(ps, 0.7f, 1.3f);
        TaniFxBuilder.Fade(ps, Color.white, Color.white, 0.3f);
    }

    private void BuildPlume()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Plume", _smokeMaterial, _plumeCount, _plumeLife, _plumeSpeed, _plumeSize);
        ParticleSystem.MainModule main = ps.main;
        main.startColor = _plumeColor;
        main.gravityModifier = -0.03f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 15f;
        shape.radius = 0.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        TaniFxBuilder.Drag(ps, 1.5f);
        TaniFxBuilder.Grow(ps, 0.8f, 1.3f);
        TaniFxBuilder.Fade(ps, Color.white, Color.white, 0.25f);

        ParticleSystem.RotationOverLifetimeModule rotation = ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
    }

    private void BuildEmbers()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Embers", _emberMaterial, _emberCount, _emberLife, _emberSpeed, _emberSize);
        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_emberHot, _emberCool);
        main.gravityModifier = 0.45f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        TaniFxBuilder.Drag(ps, 0.8f);

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.8f;
        noise.frequency = 1.2f;
        noise.scrollSpeed = 0.5f;

        TaniFxBuilder.Fade(ps, Color.white, new Color(1f, 0.35f, 0.25f, 1f), 0.6f);
        TaniFxBuilder.Stretch(ps, 0.06f);
    }

    private void BuildGroundFlash()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Ground Flash", _emberMaterial, 1,
            new Vector2(_flashLife, _flashLife), Vector2.zero, new Vector2(_flashSize, _flashSize));
        ParticleSystem.MainModule main = ps.main;
        main.startColor = _flashColor;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ps.transform.localPosition = new Vector3(0f, 0.1f, 0f);

        TaniFxBuilder.Grow(ps, 0.6f, 1f);
        TaniFxBuilder.Fade(ps, Color.white, Color.white, 0.35f);
        ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
    }
}

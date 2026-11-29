using UnityEngine;

// แสงตอนตานียิงกระสุน (DeathBlossom) — วาบกลาง + วงประกายแตกรอบแกนยิง + สะเก็ดพุ่งไปทางเป้า + ควันจาง ๆ
// แกน Z ของตัวนี้ = ทิศยิง (TaniShootFX หมุนให้หันไปหาผู้เล่น)
public class TaniCastFX : MonoBehaviour
{
    [SerializeField] private Material _emberMaterial;
    [SerializeField] private Material _smokeMaterial;

    [Header("วาบกลาง")]
    [SerializeField, Min(0f)] private float _flashSize = 1.6f;
    [SerializeField] private Color _flashColor = new Color(1f, 0.5f, 0.2f, 1f);

    [Header("วงประกายรอบแกนยิง")]
    [SerializeField, Min(0)] private int _ringCount = 18;
    [SerializeField] private Vector2 _ringSpeed = new Vector2(3f, 5f);

    [Header("สะเก็ดพุ่งไปทางเป้า")]
    [SerializeField, Min(0)] private int _sparkCount = 22;
    [SerializeField] private Vector2 _sparkSpeed = new Vector2(8f, 14f);

    [SerializeField] private Color _hot = new Color(1f, 0.62f, 0.2f, 1f);
    [SerializeField] private Color _cool = new Color(0.85f, 0.1f, 0.04f, 1f);

    [Header("สั่นกล้อง")]
    [SerializeField, Range(0f, 1f)] private float _shakeTrauma = 0.12f;
    [SerializeField, Min(1f)] private float _shakeRadius = 20f;

    private void Awake()
    {
        if (_emberMaterial != null)
        {
            BuildFlash();
            BuildRing();
            BuildSparks();
        }
        if (_smokeMaterial != null)
            BuildSmoke();

        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            ps.Play(false);
    }

    private void Start()
    {
        TaniFxBuilder.Shake(transform.position, _shakeTrauma, _shakeRadius);
    }

    private void BuildFlash()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Flash", _emberMaterial, 1,
            new Vector2(0.18f, 0.18f), Vector2.zero, new Vector2(_flashSize, _flashSize));
        ParticleSystem.MainModule main = ps.main;
        main.startColor = _flashColor;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        TaniFxBuilder.Grow(ps, 0.5f, 1.3f);
        TaniFxBuilder.Fade(ps, Color.white, Color.white, 0.2f);
    }

    // วงกลมตั้งฉากกับทิศยิง แตกออกเป็นวงเหมือนดอกไม้บาน
    private void BuildRing()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Ring", _emberMaterial, _ringCount,
            new Vector2(0.3f, 0.5f), _ringSpeed, new Vector2(0.12f, 0.22f));
        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_hot, _cool);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;
        shape.radiusThickness = 0f;
        TaniFxBuilder.Drag(ps, 3f);
        TaniFxBuilder.Fade(ps, Color.white, new Color(1f, 0.35f, 0.25f, 1f), 0.4f);
        TaniFxBuilder.Stretch(ps, 0.05f);
    }

    private void BuildSparks()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Sparks", _emberMaterial, _sparkCount,
            new Vector2(0.25f, 0.5f), _sparkSpeed, new Vector2(0.04f, 0.09f));
        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_hot, _cool);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = 0.05f;
        TaniFxBuilder.Drag(ps, 2f);
        TaniFxBuilder.Fade(ps, Color.white, new Color(1f, 0.35f, 0.25f, 1f), 0.5f);
        TaniFxBuilder.Stretch(ps, 0.05f);
    }

    private void BuildSmoke()
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, "Smoke", _smokeMaterial, 5,
            new Vector2(0.6f, 0.9f), new Vector2(0.4f, 1f), new Vector2(0.5f, 0.9f));
        ParticleSystem.MainModule main = ps.main;
        main.startColor = new Color(0.25f, 0.08f, 0.06f, 0.45f);
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;
        TaniFxBuilder.Drag(ps, 1.5f);
        TaniFxBuilder.Grow(ps, 0.7f, 1.4f);
        TaniFxBuilder.Fade(ps, Color.white, Color.white, 0.2f);
    }
}

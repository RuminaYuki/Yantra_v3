using System.Collections.Generic;
using UnityEngine;

// ออร่ารอบตัวตานีแบบ Nen ใน HxH — เส้นออร่าบาง ๆ ลอยขึ้นจากรอบตัวแล้วส่ายเป็นคลื่น + ไอร้อนบิดภาพ (distortion)
// เส้นออร่า = particle ที่ตัวเองมองไม่เห็น (ขนาด 0) เหลือแต่หาง (trail) เป็นเส้น
// ใส่ Ring Interval > 0 = ปล่อยวงคลื่น distortion + วงประกายแผ่ออกรอบตัวเป็นระยะ (ตอนซัมม่อน)
// ใส่ Strand Orbit = เส้นหมุนวนเป็นเกลียวรอบตัว (ตอนซัมม่อน ให้ต่างจากตอนเหนื่อยที่ลอยตรง)
// ใส่ Breathe > 0 = ออร่าแรง-เบาเป็นจังหวะเหมือนหอบหายใจ (ตอนรอโดน Glory)
// เปิดค้างด้วย Hold() ทุกเฟรม (HoldAuraActionSO) — ไม่มีใครเรียกแล้วค่อย ๆ ดับเอง
public class TaniAuraFX : MonoBehaviour
{
    [Tooltip("วัสดุเรือง (ShotParticle Shape 1) — ใช้วาดเส้นออร่า")]
    [SerializeField] private Material _emberMaterial;

    [Tooltip("distortion ไอร้อน (Tani_Distortion_Haze)")]
    [SerializeField] private Material _hazeMaterial;

    [Tooltip("distortion วงคลื่น (Tani_Distortion_Ring) — ใช้ตอน Ring Interval > 0")]
    [SerializeField] private Material _ringMaterial;

    [Header("ขนาดตัว")]
    [SerializeField, Min(0.1f)] private float _height = 1.9f;
    [SerializeField, Min(0.05f)] private float _radius = 0.35f;

    [Header("เส้นออร่า")]
    [Tooltip("เส้นต่อวินาที")]
    [SerializeField, Min(0f)] private float _strandRate = 14f;
    [SerializeField] private Vector2 _strandLife = new Vector2(1f, 1.6f);
    [Tooltip("ความเร็วลอยขึ้น (เมตร/วินาที)")]
    [SerializeField] private Vector2 _strandRise = new Vector2(0.9f, 1.5f);
    [Tooltip("ความยาวหาง เทียบกับอายุ (0-1)")]
    [SerializeField, Range(0.05f, 1f)] private float _strandLength = 0.5f;
    [SerializeField, Min(0.005f)] private float _strandWidth = 0.07f;
    [Tooltip("ส่ายเป็นคลื่นแค่ไหน")]
    [SerializeField, Min(0f)] private float _strandWave = 0.35f;
    [Tooltip("หมุนวนรอบตัวเป็นเกลียว (เรเดียน/วินาที) 0 = ลอยขึ้นตรง ๆ")]
    [SerializeField] private float _strandOrbit;
    [SerializeField] private Color _strandCore = new Color(1f, 0.85f, 0.5f, 0.75f);
    [SerializeField] private Color _strandEdge = new Color(1f, 0.55f, 0.15f, 0.55f);

    [Header("แสงเรืองจาง ๆ คลุมตัว (0 = ไม่มี)")]
    [SerializeField, Min(0f)] private float _glowRate = 4f;
    [SerializeField] private Color _glowColor = new Color(1f, 0.7f, 0.3f, 0.1f);

    [Header("Distortion ไอร้อน")]
    [SerializeField, Min(0f)] private float _hazeRate = 5f;
    [SerializeField] private Vector2 _hazeSize = new Vector2(1f, 1.6f);

    [Header("วงคลื่นแผ่ออก (0 = ไม่มี)")]
    [SerializeField, Min(0f)] private float _ringInterval;
    [SerializeField, Min(0.5f)] private float _ringSize = 12f;
    [SerializeField, Min(0.1f)] private float _ringLife = 0.9f;
    [SerializeField, Min(0)] private int _ringSparkCount = 28;
    [SerializeField] private Color _ringColor = new Color(1f, 0.6f, 0.2f, 1f);

    [Header("หอบหายใจ (0 = คงที่)")]
    [Tooltip("ช่วงเบาสุดเหลือกี่ส่วน — 0.7 = เบาสุดเหลือ 30%")]
    [SerializeField, Range(0f, 1f)] private float _breathe;
    [SerializeField, Min(0.2f)] private float _breathePeriod = 1.8f;

    private readonly List<ParticleSystem> _systems = new List<ParticleSystem>();
    private readonly List<ParticleSystem> _loops = new List<ParticleSystem>();
    private readonly List<float> _loopRates = new List<float>();
    private float _holdUntil;
    private bool _playing;

    private void Awake()
    {
        if (_emberMaterial != null)
        {
            BuildStrands();
            if (_glowRate > 0f)
                BuildGlow();
        }
        if (_hazeMaterial != null)
            BuildHaze();
        if (_ringInterval > 0f)
            BuildRings();
    }

    public void Hold()
    {
        _holdUntil = Time.time + 0.3f;
        if (_playing)
            return;
        _playing = true;
        Debug.Log($"[TaniAura] เปิด {name} (ระบบ {_systems.Count})", this);
        foreach (ParticleSystem ps in _systems)
            ps.Play(false);
    }

    private void Update()
    {
        if (!_playing)
            return;

        if (Time.time >= _holdUntil)
        {
            _playing = false;
            foreach (ParticleSystem ps in _systems)
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        if (_breathe > 0f)
            Breathe();
    }

    private void Breathe()
    {
        float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / _breathePeriod);
        float k = Mathf.Lerp(1f - _breathe, 1f, wave * wave);
        for (int i = 0; i < _loops.Count; i++)
        {
            ParticleSystem.EmissionModule emission = _loops[i].emission;
            emission.rateOverTimeMultiplier = _loopRates[i] * k;
        }
    }

    private void Loop(ParticleSystem ps, float rate)
    {
        TaniFxBuilder.Loop(ps, rate);
        _loops.Add(ps);
        _loopRates.Add(rate);
    }

    private ParticleSystem Add(string name, Material material, Vector2 life, Vector2 speed, Vector2 size, bool local)
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, name, material, 1, life, speed, size);
        if (local)
        {
            ParticleSystem.MainModule main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }
        _systems.Add(ps);
        return ps;
    }

    // เส้นออร่าเกิดบนผิวทรงกระบอกรอบตัว ลอยขึ้นตรง ๆ แล้ว noise ทำให้ส่ายเป็นคลื่น
    private void BuildStrands()
    {
        ParticleSystem ps = Add("Aura Strands", _emberMaterial, _strandLife, _strandRise, Vector2.zero, true);
        Loop(ps, _strandRate);

        ParticleSystem.MainModule main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_strandCore, _strandEdge);

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.ConeVolume;
        shape.angle = 4f;
        shape.radius = _radius;
        shape.radiusThickness = 0f;
        shape.length = _height * 0.85f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.position = new Vector3(0f, _height * 0.05f, 0f);

        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.2f, 0.6f);

        if (Mathf.Abs(_strandOrbit) > 0.001f)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0f;
            velocity.y = 0f;
            velocity.z = 0f;
            velocity.orbitalX = 0f;
            velocity.orbitalY = _strandOrbit;
            velocity.orbitalZ = 0f;
        }

        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = _strandWave;
        noise.frequency = 0.9f;
        noise.scrollSpeed = 0.4f;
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
        trails.sizeAffectsLifetime = false;
        trails.inheritParticleColor = true;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(_strandWidth, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0.15f)));

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.trailMaterial = _emberMaterial;
    }

    // แสงจาง ๆ คลุมทั้งตัว ให้ดูมีพลังห่อตัวอยู่ ไม่ใช่แค่เส้น
    private void BuildGlow()
    {
        ParticleSystem ps = Add("Aura Glow", _emberMaterial, new Vector2(1f, 1.4f), new Vector2(0.15f, 0.3f), new Vector2(1.2f, 1.8f), true);
        Loop(ps, _glowRate);
        TaniFxBuilder.BodyVolume(ps, _radius * 0.6f, _height * 0.8f);
        ParticleSystem.MainModule main = ps.main;
        main.startColor = _glowColor;
        TaniFxBuilder.FadeInOut(ps, Color.white, Color.white, 0.3f, 0.6f);
    }

    // ไอร้อนบิดภาพรอบตัว — ความจางอยู่ใน flipbook ของ texture แล้ว
    private void BuildHaze()
    {
        ParticleSystem ps = Add("Heat Haze", _hazeMaterial, new Vector2(1f, 1.4f), new Vector2(0.3f, 0.6f), _hazeSize, true);
        Loop(ps, _hazeRate);
        TaniFxBuilder.BodyVolume(ps, _radius, _height * 0.9f);
        TaniFxBuilder.Flipbook(ps, 4, 4);
    }

    private void BuildRings()
    {
        if (_ringMaterial != null)
        {
            ParticleSystem wave = Add("Ring Wave", _ringMaterial, new Vector2(_ringLife, _ringLife), Vector2.zero, new Vector2(_ringSize, _ringSize), false);
            TaniFxBuilder.Repeat(wave, _ringInterval);
            ParticleSystem.MainModule waveMain = wave.main;
            waveMain.maxParticles = 4;
            waveMain.startRotation = 0f;
            ParticleSystem.ShapeModule shape = wave.shape;
            shape.enabled = false;
            wave.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            TaniFxBuilder.Flipbook(wave, 4, 4);
            wave.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        if (_emberMaterial != null && _ringSparkCount > 0)
        {
            ParticleSystem sparks = Add("Ring Sparks", _emberMaterial, new Vector2(0.5f, 0.8f), new Vector2(6f, 9f), new Vector2(0.12f, 0.22f), false);
            ParticleSystem.MainModule main = sparks.main;
            main.maxParticles = _ringSparkCount * 2;
            main.startColor = _ringColor;
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)_ringSparkCount) });
            TaniFxBuilder.Repeat(sparks, _ringInterval);
            TaniFxBuilder.FlatRing(sparks, 0.4f, 0.2f);
            TaniFxBuilder.Drag(sparks, 2.5f);
            TaniFxBuilder.Fade(sparks, Color.white, new Color(1f, 0.35f, 0.25f, 1f), 0.4f);
            TaniFxBuilder.Stretch(sparks, 0.04f);
        }
    }
}

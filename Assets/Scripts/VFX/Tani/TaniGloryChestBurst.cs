using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// แสงออร่าพุ่งออกจากอกตานีตอนโดน Glory — ทุกจังหวะที่โดนกระชาก (ตั้งเวลาให้ตรงกับเลือดกระเด็น)
// จังหวะสุดท้ายแรงสุด แล้วแสงไหลออกจากอกต่อเนื่องจนท่าจบ
// Release() = แสงระเบิดครั้งใหญ่ตอนเริ่มสลาย (ต่อเข้าช่อง On Dissolve Started ของ DissolveVFXPlayer)
// หาท่า Glory เองจาก PairedAnimationActor แบบเดียวกับ GloryBloodTrigger
public class TaniGloryChestBurst : MonoBehaviour
{
    [Tooltip("จุดที่แสงพุ่งออก (อก) — เว้นว่าง = กระดูกอกของ Animator (Humanoid)")]
    [SerializeField] private Transform _point;

    [Tooltip("วัสดุเรือง (ShotParticle Shape 1)")]
    [SerializeField] private Material _emberMaterial;

    [Tooltip("distortion วงคลื่น (Tani_Distortion_Ring) — ไม่ใส่ก็ได้")]
    [SerializeField] private Material _ringMaterial;

    [Tooltip("ท่าเล่นไปกี่วินาทีถึงแสงพุ่ง นับจากตอนท่าเริ่มจริง — ตัวสุดท้ายแรงสุด")]
    [SerializeField] private List<float> _burstTimes = new List<float> { 0.7f, 1.7f, 2.7f };

    [SerializeField] private Color _core = new Color(1f, 0.92f, 0.7f, 1f);
    [SerializeField] private Color _edge = new Color(1f, 0.55f, 0.15f, 1f);

    [Header("ความแรง")]
    [SerializeField, Min(0)] private int _rayCount = 16;
    [SerializeField, Min(0.1f)] private float _flashSize = 1.4f;
    [Tooltip("แสงไหลออกจากอก (เส้นต่อวินาที)")]
    [SerializeField, Min(0f)] private float _flowRate = 28f;
    [Tooltip("จังหวะสุดท้าย / ตอนสลาย แรงกว่าปกติกี่เท่า")]
    [SerializeField, Min(1f)] private float _finalScale = 2.2f;
    [SerializeField, Range(0f, 1f)] private float _shake = 0.25f;

    [Header("เสียง (ไม่ใส่ก็ได้)")]
    [Tooltip("เล่นตอนจังหวะสุดท้าย และตอนเริ่มสลาย")]
    [SerializeField] private SoundID _burstSound;

    private PairedAnimationActor _actor;
    private ParticleSystem _flash;
    private ParticleSystem _rays;
    private ParticleSystem _flow;
    private ParticleSystem _ring;
    private Transform _root;
    private bool _wasPlaying;

    private void Awake()
    {
        _actor = GetComponentInParent<PairedAnimationActor>();
        if (_actor == null)
            _actor = GetComponentInChildren<PairedAnimationActor>();

        if (_point == null && TryGetComponent(out Animator animator) && animator.isHuman)
        {
            _point = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (_point == null)
                _point = animator.GetBoneTransform(HumanBodyBones.Chest);
        }
        if (_point == null)
            _point = transform;

        if (_emberMaterial != null)
            Build();
    }

    private void OnDisable() => StopAllCoroutines();

    // ตามอกไปแต่ไม่เป็นลูกของกระดูก — กระดูกจาก FBX อาจมีสเกล/หมุนแปลก ๆ ทำให้ขนาดเอฟเฟคเพี้ยน
    private void LateUpdate()
    {
        if (_root != null)
            _root.position = _point.position;
    }

    private void Update()
    {
        bool playing = IsGloryPlaying();
        if (playing && !_wasPlaying)
        {
            StopAllCoroutines();
            StartCoroutine(GloryRoutine());
        }
        _wasPlaying = playing;
    }

    // ระเบิดแสงครั้งใหญ่ แล้วไหลต่ออีกครู่ (ตอนเริ่มสลาย)
    public void Release()
    {
        if (_flash == null)
            return;
        StopAllCoroutines();
        Burst(_finalScale * 1.3f);
        StartCoroutine(FlowFor(1.4f));
    }

    private bool IsGloryPlaying()
    {
        if (_actor == null)
            return false;
        PairedRequest request = _actor.CurrentRequest;
        return request.Animation != null && request.Type == PairedActionType.Glory &&
               !_actor.IsPreparing && !_actor.IsFinished;
    }

    private IEnumerator GloryRoutine()
    {
        var times = new List<float>(_burstTimes);
        times.Sort();

        float elapsed = 0f;
        for (int i = 0; i < times.Count; i++)
        {
            while (elapsed < times[i])
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (!IsGloryPlaying())
                {
                    StopFlow();
                    yield break;
                }
            }

            bool last = i == times.Count - 1;
            Burst(last ? _finalScale : 1f);
            if (i == 0)
                StartFlow();
        }

        while (IsGloryPlaying())
            yield return null;
        StopFlow();
    }

    private IEnumerator FlowFor(float seconds)
    {
        StartFlow();
        yield return new WaitForSeconds(seconds);
        StopFlow();
    }

    private void Burst(float scale)
    {
        if (_flash == null)
            return;

        var flash = new ParticleSystem.EmitParams { startSize = _flashSize * scale, applyShapeToPosition = true };
        _flash.Emit(flash, 1);
        _rays.Emit(Mathf.RoundToInt(_rayCount * scale));
        if (_ring != null)
        {
            var ring = new ParticleSystem.EmitParams { startSize = 2.5f * scale, applyShapeToPosition = true };
            _ring.Emit(ring, 1);
        }

        TaniFxBuilder.Shake(_point.position, _shake * Mathf.Min(scale, 1.5f), 15f);
        if (scale > 1f && _burstSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(_burstSound, _point.position);
    }

    private void StartFlow()
    {
        if (_flow != null && !_flow.isEmitting)
            _flow.Play(false);
    }

    private void StopFlow()
    {
        if (_flow != null)
            _flow.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Build()
    {
        _root = new GameObject("Glory Chest Burst").transform;
        _root.SetParent(transform, false);
        _root.position = _point.position;
        Transform root = _root;

        // แสงวาบกลางอก
        _flash = TaniFxBuilder.Create(root, "Flash", _emberMaterial, 1, new Vector2(0.4f, 0.4f), Vector2.zero, new Vector2(1f, 1f));
        ParticleSystem.MainModule main = _flash.main;
        main.startColor = _core;
        main.maxParticles = 8;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        DisableEmission(_flash);
        NoShape(_flash);
        TaniFxBuilder.Grow(_flash, 0.4f, 1.6f);
        TaniFxBuilder.Fade(_flash, Color.white, _edge, 0.15f);

        // เส้นแสงพุ่งกระจายออกจากอก
        _rays = TaniFxBuilder.Create(root, "Rays", _emberMaterial, 1, new Vector2(0.25f, 0.45f), new Vector2(7f, 12f), new Vector2(0.06f, 0.12f));
        main = _rays.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_core, _edge);
        main.maxParticles = 200;
        DisableEmission(_rays);
        ParticleSystem.ShapeModule shape = _rays.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        TaniFxBuilder.Drag(_rays, 3f);
        TaniFxBuilder.Fade(_rays, Color.white, _edge, 0.3f);
        TaniFxBuilder.Stretch(_rays, 0.06f);

        // วงแสงบิดภาพขยายออกจากอก
        if (_ringMaterial != null)
        {
            _ring = TaniFxBuilder.Create(root, "Ring", _ringMaterial, 1, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2.5f, 2.5f));
            main = _ring.main;
            main.maxParticles = 8;
            main.startRotation = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            DisableEmission(_ring);
            NoShape(_ring);
            TaniFxBuilder.Flipbook(_ring, 4, 4);
        }

        // แสงไหลออกจากอกเป็นเส้น ๆ ลอยขึ้นแล้วส่าย
        _flow = TaniFxBuilder.Create(root, "Flow", _emberMaterial, 1, new Vector2(0.8f, 1.3f), new Vector2(1f, 2.5f), Vector2.zero);
        TaniFxBuilder.Loop(_flow, _flowRate);
        main = _flow.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_core, _edge);
        main.gravityModifier = -0.15f;
        shape = _flow.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;
        TaniFxBuilder.FadeInOut(_flow, Color.white, Color.white, 0.1f, 0.5f);

        ParticleSystem.NoiseModule noise = _flow.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 1f;
        noise.scrollSpeed = 0.5f;
        noise.octaveCount = 1;
        noise.damping = true;

        ParticleSystem.TrailModule trails = _flow.trails;
        trails.enabled = true;
        trails.mode = ParticleSystemTrailMode.PerParticle;
        trails.ratio = 1f;
        trails.lifetime = 0.45f;
        trails.minVertexDistance = 0.04f;
        trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
        trails.dieWithParticles = true;
        trails.sizeAffectsWidth = false;
        trails.inheritParticleColor = true;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.08f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.1f)));
        _flow.GetComponent<ParticleSystemRenderer>().trailMaterial = _emberMaterial;
    }

    private static void DisableEmission(ParticleSystem ps)
    {
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = false;
        // Emit() ต้องให้ระบบเล่นอยู่ ไม่งั้น particle ไม่ขยับ
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        ps.Play(false);
    }

    private static void NoShape(ParticleSystem ps)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
    }
}

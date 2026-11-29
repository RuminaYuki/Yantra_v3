using UnityEngine;

// คลื่นผลักตอนตานีโผล่จากดิน — วงบิดภาพแผ่ไปตามพื้น + วงบิดภาพหันหากล้องระดับอก + ฝุ่นวงแผ่ + ประกาย
// เสกด้วย SpawnEffectAtSelfActionSO คู่กับ PushPlayerActionSO (ให้ Radius เท่ากัน)
public class TaniPushWaveFX : MonoBehaviour
{
    [Tooltip("distortion วงคลื่น (Tani_Distortion_Ring)")]
    [SerializeField] private Material _ringMaterial;
    [SerializeField] private Material _smokeMaterial;
    [SerializeField] private Material _emberMaterial;

    [Tooltip("รัศมีคลื่น (เมตร) — ให้เท่ากับ Radius ของ PushPlayer")]
    [SerializeField, Min(0.5f)] private float _radius = 6f;

    [Tooltip("คลื่นวิ่งจนสุดวงกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _waveLife = 0.6f;

    [Tooltip("วงหันหากล้อง เทียบกับวงพื้น")]
    [SerializeField, Range(0f, 2f)] private float _airRingScale = 0.7f;
    [SerializeField, Min(0f)] private float _airRingHeight = 1.2f;

    [SerializeField, Min(0)] private int _dustCount = 36;
    [SerializeField] private Color _dustColor = new Color(0.45f, 0.36f, 0.28f, 0.7f);

    [SerializeField, Min(0)] private int _sparkCount = 30;
    [SerializeField] private Color _sparkColor = new Color(1f, 0.6f, 0.2f, 1f);

    private void Awake()
    {
        // วงในเท็กซ์เจอร์กว้างสุด 0.9 ของครึ่งภาพ
        float groundSize = _radius * 2f / 0.9f;

        if (_ringMaterial != null)
        {
            ParticleSystem ground = Ring("Ground Wave", groundSize, 0.3f);
            ground.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;

            if (_airRingScale > 0f)
                Ring("Air Wave", groundSize * _airRingScale, _airRingHeight);
        }

        if (_smokeMaterial != null && _dustCount > 0)
        {
            ParticleSystem dust = TaniFxBuilder.Create(transform, "Dust Ring", _smokeMaterial, _dustCount,
                new Vector2(0.6f, 1f), new Vector2(_radius * 2f, _radius * 2.6f), new Vector2(0.5f, 0.8f));
            ParticleSystem.MainModule main = dust.main;
            main.startColor = _dustColor;
            TaniFxBuilder.FlatRing(dust, 0.5f, 0.2f);
            TaniFxBuilder.Drag(dust, 3f);
            TaniFxBuilder.Grow(dust, 0.6f, 1.2f);
            TaniFxBuilder.FadeInOut(dust, Color.white, Color.white, 0.1f, 0.35f);
        }

        if (_emberMaterial != null && _sparkCount > 0)
        {
            ParticleSystem sparks = TaniFxBuilder.Create(transform, "Sparks", _emberMaterial, _sparkCount,
                new Vector2(0.4f, 0.7f), new Vector2(_radius * 1.5f, _radius * 2.2f), new Vector2(0.05f, 0.1f));
            ParticleSystem.MainModule main = sparks.main;
            main.startColor = _sparkColor;
            TaniFxBuilder.FlatRing(sparks, 0.4f, 0.5f);
            TaniFxBuilder.Drag(sparks, 2.5f);
            TaniFxBuilder.Fade(sparks, Color.white, new Color(1f, 0.35f, 0.25f, 1f), 0.4f);
            TaniFxBuilder.Stretch(sparks, 0.04f);
        }

        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
            ps.Play(false);
    }

    private ParticleSystem Ring(string name, float size, float height)
    {
        ParticleSystem ps = TaniFxBuilder.Create(transform, name, _ringMaterial, 1,
            new Vector2(_waveLife, _waveLife), Vector2.zero, new Vector2(size, size));
        // หมุนไม่ได้ — ทิศบิดภาพเก็บไว้ในสีของเท็กซ์เจอร์ หมุนแล้วทิศเพี้ยน
        ParticleSystem.MainModule main = ps.main;
        main.startRotation = 0f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
        ps.transform.localPosition = new Vector3(0f, height, 0f);
        TaniFxBuilder.Flipbook(ps, 4, 4);
        return ps;
    }
}

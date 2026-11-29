using UnityEngine;
using UnityEngine.Rendering;

// ตัวช่วยสร้าง particle จากโค้ด ให้เอฟเฟคของตานีใช้ร่วมกัน (TaniEruptionFX / TaniCastFX)
public static class TaniFxBuilder
{
    // ระบบเปล่า ปล่อยทีเดียวตามจำนวน ไม่วน ลอยอยู่ในโลก (ตัวแม่ขยับ particle ไม่ตาม)
    public static ParticleSystem Create(Transform parent, string name, Material material, int count,
                                        Vector2 life, Vector2 speed, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = Mathf.Max(1, count);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, count)) });

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    // พุ่งแรงแล้วเบรก ดูหนักกว่าลอยเรื่อยเปื่อย
    public static void Drag(ParticleSystem ps, float drag)
    {
        ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = 1000f;
        limit.drag = drag;
    }

    public static void Grow(ParticleSystem ps, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, from, 0f, 2f), new Keyframe(1f, to, 0f, 0f)));
    }

    // สีจาก start → end / ทึบจนถึง holdUntil แล้วค่อยจางเป็น 0
    public static void Fade(ParticleSystem ps, Color start, Color end, float holdUntil)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, holdUntil), new GradientAlphaKey(0f, 1f) });

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    // ค่อย ๆ โผล่ (0 → inEnd) แล้วค่อย ๆ จาง (outStart → 1) ไม่วาบขึ้นมาทันที
    public static void FadeInOut(ParticleSystem ps, Color start, Color end, float inEnd, float outStart)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inEnd), new GradientAlphaKey(1f, outStart), new GradientAlphaKey(0f, 1f) });

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(gradient);
    }

    public static void Stretch(ParticleSystem ps, float velocityScale)
    {
        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1f;
        renderer.velocityScale = velocityScale;
    }

    // วนตลอด ปล่อยตามจำนวนต่อวินาที (ใช้กับออร่า)
    public static void Loop(ParticleSystem ps, float rate)
    {
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.maxParticles = Mathf.Max(8, Mathf.CeilToInt(rate * 3f));
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = rate;
        emission.SetBursts(new ParticleSystem.Burst[0]);
    }

    // ปล่อยเป็นชุดซ้ำทุก interval วินาที (ใช้กับวงคลื่นของออร่า)
    public static void Repeat(ParticleSystem ps, float interval)
    {
        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = Mathf.Max(0.05f, interval);
    }

    public static void Flipbook(ParticleSystem ps, int tilesX, int tilesY)
    {
        ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = tilesX;
        sheet.numTilesY = tilesY;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
    }

    // ปล่อยจากทั้งตัว (กล่องสูงเท่าตัวละคร) พุ่งขึ้น
    public static void BodyVolume(ParticleSystem ps, float radius, float height)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radius * 2f, radius * 2f, height);
        shape.rotation = new Vector3(-90f, 0f, 0f);
        shape.position = new Vector3(0f, height * 0.5f, 0f);
    }

    // วงแบนราบกับพื้น แผ่ออกรอบตัว
    public static void FlatRing(ParticleSystem ps, float radius, float height)
    {
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius;
        shape.radiusThickness = 0f;
        shape.rotation = new Vector3(90f, 0f, 0f);
        shape.position = new Vector3(0f, height, 0f);
    }

    // ยิ่งใกล้กล้องยิ่งสั่นแรง ไกลกว่า radius ไม่สั่น
    public static void Shake(Vector3 position, float trauma, float radius)
    {
        CameraShaker shaker = CameraShaker.Instance;
        if (shaker == null || trauma <= 0f)
            return;

        float strength = 1f;
        Camera cam = Camera.main;
        if (cam != null)
            strength = 1f - Mathf.Clamp01(Vector3.Distance(cam.transform.position, position) / Mathf.Max(0.01f, radius));
        if (strength > 0f)
            shaker.AddTrauma(trauma * strength);
    }
}

using UnityEngine;
using Yuki.Learning.StateMachine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// เสก prefab เอฟเฟค (เช่น GroundBurst ฝุ่น + เศษดิน) ที่ตำแหน่งตัวละครตอนเข้า state แล้วลบทิ้งเองเมื่อเล่นจบ
// เสกแยกออกมาในโลก ไม่ติดตัว — ตัวละครมุดลงดิน / เดินออกไป เศษดินยังพุ่งอยู่ที่เดิม
// อยากให้ตรงจังหวะท่า: ใส่ไว้ใน Timed Action (Anim Normalized) แทนการใส่ตรง ๆ ใน state
// Self Anchor ว่าง = ตำแหน่งตัวละครเจ้าของ state machine / ใส่ = ตำแหน่งตัวลูกที่ Anchor ชี้
[UseSelfAnchor]
[CreateAssetMenu(
    fileName = "SpawnEffectAtSelf_Action",
    menuName = "YUKI Learning State Machine/StateMachineList/Actions/VFX/Spawn Effect At Self")]
public class SpawnEffectAtSelfActionSO : StateActionSO
{
    [Tooltip("prefab เอฟเฟค — ต้องเล่นเองตอนเกิด (Particle ติ๊ก Play On Awake / VFX Graph มี Initial Event)")]
    [SerializeField] private GameObject _prefab;

    [Tooltip("เลื่อนจากตำแหน่งตัวละคร (เมตร ตามแกนโลก)")]
    [SerializeField] private Vector3 _offset;

    [Tooltip("ลบทิ้งหลังกี่วินาที — ให้นานกว่าเอฟเฟคเล่นจบ / 0 = ไม่ลบ")]
    [SerializeField, Min(0f)] private float _lifetime = 3f;

    protected override StateAction OnCreateAction(StateMachine stateMachine)
    {
        return new SpawnEffectAtSelfAction(_prefab, _offset, _lifetime);
    }
}

public class SpawnEffectAtSelfAction : StateAction
{
    private readonly GameObject _prefab;
    private readonly Vector3 _offset;
    private readonly float _lifetime;
    private AnchorReference<Transform> _at;

    public SpawnEffectAtSelfAction(GameObject prefab, Vector3 offset, float lifetime)
    {
        _prefab = prefab;
        _offset = offset;
        _lifetime = lifetime;
    }

    public override void Awake(StateMachine stateMachine)
    {
        _at = new AnchorReference<Transform>(stateMachine, this);
    }

    public override void OnStateEnter()
    {
        if (_prefab == null || !_at.TryGet(out Transform at))
            return;

        GameObject effect = Object.Instantiate(_prefab, at.position + _offset, Quaternion.identity);
        if (_lifetime > 0f)
            Object.Destroy(effect, _lifetime);
    }

    public override void OnUpdate() { }
}

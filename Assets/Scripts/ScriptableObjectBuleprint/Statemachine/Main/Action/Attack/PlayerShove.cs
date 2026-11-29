using UnityEngine;

// แรงผลักจากภายนอกที่ผู้เล่นโดน (เช่น ตานีผลัก) — ขยับผ่าน CharacterController ซ้อนกับการเดินปกติ
// PushPlayerActionSO ใส่ให้ตัวผู้เล่นเองตอนโดนครั้งแรก ไม่ต้องวางใน prefab
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class PlayerShove : MonoBehaviour
{
    private CharacterController _controller;
    private Vector3 _velocity;
    private float _deceleration;
    private Vector3 _nudge;

    public static PlayerShove Get(CharacterController controller)
    {
        if (!controller.TryGetComponent(out PlayerShove shove))
            shove = controller.gameObject.AddComponent<PlayerShove>();
        return shove;
    }

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    // กระเด็นออกแล้วค่อย ๆ เบรก (deceleration = เมตร/วินาที²) / โดนซ้อนเอาแรงที่มากกว่า
    public void Impulse(Vector3 velocity, float deceleration)
    {
        velocity.y = 0f;
        if (velocity.sqrMagnitude < _velocity.sqrMagnitude)
            return;

        _velocity = velocity;
        _deceleration = deceleration;
    }

    // ขยับตามระยะนี้ในเฟรมนี้ (ใช้ดันต่อเนื่อง)
    public void Nudge(Vector3 displacement)
    {
        displacement.y = 0f;
        _nudge += displacement;
    }

    private void Update()
    {
        Vector3 move = _nudge + _velocity * Time.deltaTime;
        _nudge = Vector3.zero;
        _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, _deceleration * Time.deltaTime);

        // ผู้เล่นโดนจับ / อยู่ในคัตซีน (ปิด CharacterController) = ไม่ขยับ
        if (move.sqrMagnitude < 0.000001f || !_controller.enabled)
            return;

        _controller.Move(move);
    }
}

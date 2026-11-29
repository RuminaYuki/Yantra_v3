using UnityEngine;

// ใส่บน GameObject เดียวกับ Animator + ProjectileShooter ของตานี (EnemyController)
// Animation Event "Shoot" ในท่า DeathBlossom เรียกทุก component ที่มีเมธอด Shoot บนตัวนี้ — เลยได้จังหวะเดียวกับกระสุนออกพอดี
// ไม่ต้องแก้ ProjectileShooter
public class TaniShootFX : MonoBehaviour
{
    [Tooltip("prefab แสงตอนยิง (Tani_CastFlash)")]
    [SerializeField] private GameObject _effect;

    [Tooltip("จุดที่กระสุนออก — ตัวเดียวกับ Fire Point ของ ProjectileShooter")]
    [SerializeField] private Transform _firePoint;

    [Tooltip("หันเอฟเฟคไปหาผู้เล่น (กล้อง) — ปิด = ใช้ทิศของ Fire Point")]
    [SerializeField] private bool _faceCamera = true;

    [SerializeField, Min(0.1f)] private float _lifetime = 1.5f;

    public void Shoot()
    {
        if (_effect == null || _firePoint == null)
            return;

        Vector3 position = _firePoint.position;
        Quaternion rotation = _firePoint.rotation;
        Camera cam = Camera.main;
        if (_faceCamera && cam != null)
        {
            Vector3 toCamera = cam.transform.position - position;
            if (toCamera.sqrMagnitude > 0.001f)
                rotation = Quaternion.LookRotation(toCamera);
        }

        Destroy(Instantiate(_effect, position, rotation), _lifetime);
    }
}

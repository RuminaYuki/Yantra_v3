using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// เปิด Debug panel แล้วพิมพ์รหัสลับอีกชั้น (ค่าเริ่ม 6776) → ปุ่ม "Motorcycle" โผล่ในหมวด Game Setting
// กดปุ่ม = เสกมอไซค์ข้าง ๆ ผู้เล่น (มีได้คันเดียว เสกใหม่ = คันเก่าหาย)
// ปลดแล้วอยู่ไปจนปิดเกม — ปิดเปิด panel ใหม่ปุ่มก็ยังอยู่
public class DebugSecretUnlock : MonoBehaviour
{
    [Tooltip("เว้นว่าง = หาจากตัวเอง")]
    [SerializeField] private DebugPanel _panel;
    [SerializeField] private string _code = "6776";

    [Header("ปุ่มที่โผล่มา")]
    [Tooltip("ปุ่มต้นแบบ — ก๊อปหน้าตามาวางต่อท้ายในแถวเดียวกัน")]
    [SerializeField] private Button _buttonTemplate;
    [SerializeField] private string _buttonText = "Motorcycle";
    [SerializeField] private Color _buttonFlash = new Color(1f, 0.8f, 0.2f, 1f);

    [Header("มอไซค์")]
    [SerializeField] private GameObject _motorcyclePrefab;
    [Tooltip("เสกห่างจากผู้เล่นไปทางขวากี่เมตร")]
    [SerializeField, Min(1f)] private float _spawnSide = 2.2f;
    [SerializeField] private bool _closePanelAfterSpawn = true;

    [Header("เสียง")]
    [SerializeField] private SoundID _unlockSound;

    private static bool s_unlocked;

    private string _typed = "";
    private Keyboard _keyboard;
    private Button _spawnButton;
    private Image _spawnImage;
    private Color _imageColor;
    private float _flash;

    private void Awake()
    {
        if (_panel == null)
            _panel = GetComponent<DebugPanel>();
    }

    private void OnDisable()
    {
        if (_keyboard != null)
            _keyboard.onTextInput -= OnTextInput;
        _keyboard = null;
    }

    private void Update()
    {
        if (Keyboard.current != _keyboard)
        {
            if (_keyboard != null)
                _keyboard.onTextInput -= OnTextInput;
            _keyboard = Keyboard.current;
            if (_keyboard != null)
                _keyboard.onTextInput += OnTextInput;
        }

        if (s_unlocked && _spawnButton == null)
            CreateButton();

        if (_flash > 0f && _spawnButton != null)
        {
            _flash = Mathf.Max(0f, _flash - Time.unscaledDeltaTime);
            float t = _flash / 1.2f;
            float blink = Mathf.Sin(t * Mathf.PI * 8f) > 0f ? 1f : 0f;
            _spawnButton.transform.localScale = Vector3.one * (1f + 0.25f * t * t);
            if (_spawnImage != null)
                _spawnImage.color = Color.Lerp(_imageColor, _buttonFlash, blink * t);
        }
    }

    private void OnTextInput(char c)
    {
        if (_panel == null || !_panel.IsOpen || string.IsNullOrEmpty(_code))
        {
            _typed = "";
            return;
        }
        if (char.IsControl(c))
            return;

        _typed += char.ToLowerInvariant(c);
        if (_typed.Length > _code.Length)
            _typed = _typed.Substring(_typed.Length - _code.Length);

        if (_typed == _code.ToLowerInvariant())
        {
            _typed = "";
            Unlock();
        }
    }

    private void Unlock()
    {
        bool first = !s_unlocked;
        s_unlocked = true;
        CreateButton();
        _flash = 1.2f;

        if (_unlockSound != null && SoundManager.Instance != null)
            SoundManager.Instance.PlayUISFX(_unlockSound);
        if (first)
            Debug.Log("[Debug] ปลดล็อกมอไซค์ลับแล้ว", this);
    }

    private void CreateButton()
    {
        if (_spawnButton != null || _buttonTemplate == null)
            return;

        GameObject copy = Instantiate(_buttonTemplate.gameObject, _buttonTemplate.transform.parent);
        copy.name = "Motorcycle (Button)";
        copy.transform.SetAsLastSibling();

        _spawnButton = copy.GetComponent<Button>();
        _spawnButton.onClick = new Button.ButtonClickedEvent();
        _spawnButton.onClick.AddListener(Spawn);

        TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = _buttonText;

        _spawnImage = copy.GetComponent<Image>();
        if (_spawnImage != null)
            _imageColor = _spawnImage.color;
    }

    public void Spawn()
    {
        if (_motorcyclePrefab == null)
        {
            Debug.LogWarning("[Debug] ยังไม่ได้ใส่ prefab มอไซค์", this);
            return;
        }

        PlayerLocomotion player = PlayerLookup.Find<PlayerLocomotion>();
        if (player == null)
        {
            Debug.LogWarning("[Debug] หาผู้เล่นไม่เจอ เสกมอไซค์ไม่ได้", this);
            return;
        }

        MotorcycleRide old = MotorcycleRide.Current;
        if (old != null)
        {
            if (old.IsRiding)
            {
                Debug.Log("[Debug] ขี่มอไซค์อยู่ ลงก่อนค่อยเสกใหม่", this);
                return;
            }
            Destroy(old.gameObject);
        }

        Transform p = player.transform;
        Vector3 forward = Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 point = p.position + right * _spawnSide + forward * 0.5f;

        if (Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~((1 << 6) | (1 << 7)), QueryTriggerInteraction.Ignore))
            point = hit.point;

        Instantiate(_motorcyclePrefab, point + Vector3.up * 0.05f, Quaternion.LookRotation(forward));
        Debug.Log("[Debug] เสกมอไซค์", this);

        if (_closePanelAfterSpawn && _panel != null)
            _panel.Close();
    }
}

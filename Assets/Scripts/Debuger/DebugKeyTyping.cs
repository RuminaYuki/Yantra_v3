using System.Text;
using UnityEngine.InputSystem;

// อ่านตัวอักษร/ตัวเลขจากตำแหน่งปุ่มจริงบนคีย์บอร์ด (ไม่ใช่ข้อความที่พิมพ์ออกมา)
// คีย์บอร์ดเป็นภาษาไทยหรือ IME เปิดอยู่ก็ยังพิมพ์รหัสติด
public static class DebugKeyTyping
{
    private static readonly StringBuilder s_sb = new StringBuilder(8);

    public static string ReadThisFrame(Keyboard keyboard)
    {
        if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame)
            return string.Empty;

        s_sb.Clear();
        for (Key k = Key.A; k <= Key.Z; k++)
            if (keyboard[k].wasPressedThisFrame) s_sb.Append((char)('a' + (k - Key.A)));
        for (Key k = Key.Digit1; k <= Key.Digit9; k++)
            if (keyboard[k].wasPressedThisFrame) s_sb.Append((char)('1' + (k - Key.Digit1)));
        if (keyboard[Key.Digit0].wasPressedThisFrame) s_sb.Append('0');
        for (Key k = Key.Numpad0; k <= Key.Numpad9; k++)
            if (keyboard[k].wasPressedThisFrame) s_sb.Append((char)('0' + (k - Key.Numpad0)));
        return s_sb.ToString();
    }
}

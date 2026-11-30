using System.Windows.Input;
using FocusCurtain.Native;

namespace FocusCurtain.Models;

/// <summary>
/// 全局快捷键 / 修饰键组合绑定模型（支持 JSON 持久化与录制）
/// </summary>
public sealed class HotkeyBinding
{
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }
    public bool Win { get; set; }

    /// <summary>
    /// 主键的 Win32 Virtual Key Code（0 表示仅修饰键，如滚轮调光修饰键）
    /// </summary>
    public int VirtualKey { get; set; }

    public bool HasAnyModifier => Ctrl || Alt || Shift || Win;

    public bool IsValidKeyBinding => HasAnyModifier && VirtualKey > 0;

    public bool IsValidModifierBinding => HasAnyModifier;

    public static HotkeyBinding DefaultToggle() => new()
    {
        Ctrl = true,
        Alt = true,
        VirtualKey = NativeConstants.VK_D
    };

    public static HotkeyBinding DefaultPeek() => new()
    {
        Ctrl = true,
        Alt = true,
        VirtualKey = NativeConstants.VK_SPACE
    };

    public static HotkeyBinding DefaultScrollModifiers() => new()
    {
        Ctrl = true,
        Alt = true,
        VirtualKey = 0
    };

    public static HotkeyBinding DefaultPin() => new()
    {
        Ctrl = true,
        Alt = true,
        VirtualKey = NativeConstants.VK_P
    };

    public bool MatchesModifiers(bool ctrl, bool alt, bool shift, bool win)
    {
        return Ctrl == ctrl && Alt == alt && Shift == shift && Win == win;
    }

    public bool MatchesKeyPress(int vkCode, bool ctrl, bool alt, bool shift, bool win)
    {
        return IsValidKeyBinding && VirtualKey == vkCode && MatchesModifiers(ctrl, alt, shift, win);
    }

    public bool InvolvesKey(int vkCode)
    {
        if (VirtualKey > 0 && vkCode == VirtualKey) return true;
        if (Ctrl && (vkCode == NativeConstants.VK_CONTROL || vkCode == NativeConstants.VK_LCONTROL || vkCode == NativeConstants.VK_RCONTROL)) return true;
        if (Alt && (vkCode == NativeConstants.VK_MENU || vkCode == NativeConstants.VK_LMENU || vkCode == NativeConstants.VK_RMENU)) return true;
        if (Shift && (vkCode == NativeConstants.VK_SHIFT || vkCode == NativeConstants.VK_LSHIFT || vkCode == NativeConstants.VK_RSHIFT)) return true;
        if (Win && (vkCode == NativeConstants.VK_LWIN || vkCode == NativeConstants.VK_RWIN)) return true;
        return false;
    }

    public string ToDisplayString(string? suffix = null)
    {
        var parts = new List<string>();
        if (Ctrl) parts.Add("Ctrl");
        if (Alt) parts.Add("Alt");
        if (Shift) parts.Add("Shift");
        if (Win) parts.Add("Win");

        if (VirtualKey > 0)
        {
            parts.Add(FormatVirtualKey(VirtualKey));
        }

        if (!string.IsNullOrEmpty(suffix))
        {
            parts.Add(suffix);
        }

        return parts.Count > 0 ? string.Join(" + ", parts) : "未设置";
    }

    public static string FormatVirtualKey(int vk)
    {
        if (vk == NativeConstants.VK_SPACE) return "Space";
        Key key = KeyInterop.KeyFromVirtualKey(vk);
        if (key == Key.None) return $"0x{vk:X2}";

        string name = key.ToString();
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
            return name[1].ToString();

        return name switch
        {
            "OemTilde" or "Oem3" => "`",
            "OemMinus" => "-",
            "OemPlus" => "=",
            "OemOpenBrackets" => "[",
            "OemCloseBrackets" => "]",
            "OemPipe" or "Oem5" => "\\",
            "OemSemicolon" or "Oem1" => ";",
            "OemQuotes" or "Oem7" => "'",
            "OemComma" => ",",
            "OemPeriod" => ".",
            "OemQuestion" or "Oem2" => "/",
            _ => name
        };
    }

    public static bool IsModifierVirtualKey(int vk)
    {
        return vk is NativeConstants.VK_SHIFT or NativeConstants.VK_LSHIFT or NativeConstants.VK_RSHIFT
            or NativeConstants.VK_CONTROL or NativeConstants.VK_LCONTROL or NativeConstants.VK_RCONTROL
            or NativeConstants.VK_MENU or NativeConstants.VK_LMENU or NativeConstants.VK_RMENU
            or NativeConstants.VK_LWIN or NativeConstants.VK_RWIN;
    }
}

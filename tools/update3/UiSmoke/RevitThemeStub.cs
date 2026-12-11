// Test-only adapter; production compiles against the real Revit API.
// Both palettes are tested explicitly, not inferred from this stub.
namespace Autodesk.Revit.UI
{
    internal enum UITheme { Light, Dark }
    internal static class UIThemeManager { internal static UITheme CurrentTheme => UITheme.Light; }
}

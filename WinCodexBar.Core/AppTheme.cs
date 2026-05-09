namespace WinCodexBar.Core;

public enum AppTheme
{
    Light = 0,
    Dark = 1
}

public static class AppThemeExtensions
{
    public static string ToDisplayName(this AppTheme theme)
    {
        return theme switch
        {
            AppTheme.Dark => "Dark",
            _ => "Light"
        };
    }
}

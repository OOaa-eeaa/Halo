using System.IO;
using FocusCurtain.Models;
using FocusCurtain.Services;
using Xunit;

namespace Halo.Tests;

public sealed class CoreTests
{
    [Fact]
    public void AppSettings_DefaultsAndSanitize_WorkCorrectly()
    {
        var settings = new AppSettings
        {
            DimOpacity = 1.5,
            FadeDurationMs = -20,
            DimStepPercent = 99,
            CustomColors = new List<string> { " #112233 ", "#112233", "#aabbcc", "" }
        };

        settings.Sanitize();

        Assert.Equal(AppTheme.Cream, settings.UiTheme);
        Assert.True(settings.HideFromScreenCapture);
        Assert.False(settings.DimTaskbar);
        Assert.Equal("Ctrl + Alt + P", settings.PinHotkey.ToDisplayString());
        Assert.Equal(0.95, settings.DimOpacity);
        Assert.Equal(0, settings.FadeDurationMs);
        Assert.Equal(25, settings.DimStepPercent);
        Assert.Equal(2, settings.CustomColors.Count);
        Assert.Contains("#112233", settings.CustomColors);
        Assert.Contains("#AABBCC", settings.CustomColors);
    }

    [Fact]
    public void HotkeyBinding_MatchingAndDisplay_WorkCorrectly()
    {
        var toggle = HotkeyBinding.DefaultToggle();
        var peek = HotkeyBinding.DefaultPeek();
        var scroll = HotkeyBinding.DefaultScrollModifiers();

        Assert.True(toggle.MatchesKeyPress(0x44, true, true, false, false));
        Assert.False(toggle.MatchesKeyPress(0x44, true, false, false, false));
        Assert.Equal("Ctrl + Alt + D", toggle.ToDisplayString());

        Assert.True(peek.MatchesKeyPress(0x20, true, true, false, false));
        Assert.True(peek.InvolvesKey(0xA2)); // LCONTROL
        Assert.Equal("Ctrl + Alt + Space", peek.ToDisplayString());

        Assert.True(scroll.MatchesModifiers(true, true, false, false));
    }

    [Fact]
    public void SettingsService_SaveLoadAndExportImport_RoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "Halo_UnitTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            using var service = new SettingsService(tempDir);
            var original = new AppSettings
            {
                IsEnabled = true,
                DimOpacity = 0.65,
                DimColorHex = "#1E1205",
                UiTheme = AppTheme.Classic,
                Language = AppLanguage.EnUs,
                FadeDurationMs = 100,
                DimStepPercent = 10,
                CustomColors = new List<string> { "#112233", "#445566" },
                ExcludedProcesses = new List<string> { "Snipaste.exe" },
                AlwaysBrightProcesses = new List<string> { "PureRef.exe" },
                HighlightMode = HighlightMode.KeepLastTwoWindows,
                HideFromScreenCapture = false,
                DimTaskbar = true
            };

            service.Save(original);
            AppSettings reloaded = service.Load();

            Assert.Equal(0.65, reloaded.DimOpacity, 3);
            Assert.Equal("#1E1205", reloaded.DimColorHex);
            Assert.Equal(AppTheme.Classic, reloaded.UiTheme);
            Assert.Equal(AppLanguage.EnUs, reloaded.Language);
            Assert.Equal(100, reloaded.FadeDurationMs);
            Assert.Equal(10, reloaded.DimStepPercent);
            Assert.Equal(2, reloaded.CustomColors.Count);
            Assert.Contains("Snipaste.exe", reloaded.ExcludedProcesses);
            Assert.Contains("PureRef.exe", reloaded.AlwaysBrightProcesses);
            Assert.Equal(HighlightMode.KeepLastTwoWindows, reloaded.HighlightMode);
            Assert.False(reloaded.HideFromScreenCapture);
            Assert.True(reloaded.DimTaskbar);

            string exportFile = Path.Combine(tempDir, "backup.json");
            service.ExportTo(exportFile, reloaded);
            AppSettings? imported = service.ImportFrom(exportFile);

            Assert.NotNull(imported);
            Assert.Equal(reloaded.DimColorHex, imported!.DimColorHex);
            Assert.Equal(reloaded.UiTheme, imported.UiTheme);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}

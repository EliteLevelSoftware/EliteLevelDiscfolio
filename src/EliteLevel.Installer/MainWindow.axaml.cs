using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using EliteLevel.Install;
using EliteLevel.Updates;

namespace EliteLevel.Installer;

public sealed class MainWindow : Window
{
    private readonly InstallerProfile _profile = InstallerProfile.Load();
    private readonly TextBlock _heading;
    private readonly TextBlock _body;
    private readonly Border _fill;
    private readonly Button _primary;
    private readonly Button _secondary;
    private readonly string _version;
    private readonly Border _justMe;
    private readonly Border _everyone;
    private readonly TextBlock _path;
    private readonly Button _change;
    private readonly Button _useDefault;
    private InstallAudience _audience = InstallAudience.CurrentUser;
    private string? _customDirectory;
    private string? _installedDirectory;
    private bool _working;
    private bool _finished;

    public MainWindow()
    {
        _version = ProductVersionText.Read(typeof(MainWindow).Assembly);
        Title = _profile.ProductName + " " + _version + " Setup";
        Width = 520;
        Height = 640;
        MinWidth = 420;
        MinHeight = 600;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SystemDecorations = SystemDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        ExtendClientAreaToDecorationsHint = true;

        _heading = new TextBlock
        {
            Text = _profile.ProductName + " " + _version + " by " + _profile.Publisher,
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            TextWrapping = TextWrapping.Wrap
        };
        _body = new TextBlock
        {
            Text = "Choose who this copy is for, then install.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("ElText2Brush")
        };
        _justMe = ChoiceCard(InstallAudienceChoice.JustMe, "This account. No administrator.", true);
        _everyone = ChoiceCard(InstallAudienceChoice.Everyone, "Everyone on this computer. Administrator required.", false);
        _justMe.PointerPressed += (_, _) => Select(InstallAudience.CurrentUser);
        _everyone.PointerPressed += (_, _) => Select(InstallAudience.AllUsers);
        _path = new TextBlock
        {
            FontSize = 12,
            FontFamily = Font("ElFontMono"),
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("ElText2Brush")
        };
        _change = new Button { Content = "Change location…", Classes = { "el-secondary" } };
        _change.Click += async (_, _) => await ChooseLocationAsync();
        _useDefault = new Button { Content = "Use default", Classes = { "el-secondary" }, IsVisible = false };
        _useDefault.Click += (_, _) =>
        {
            _customDirectory = null;
            ShowLocation();
        };
        ShowLocation();
        _fill = new Border
        {
            Width = 0,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
            Background = Brush("ElGradProgress"),
            CornerRadius = new CornerRadius(2)
        };
        _primary = new Button { Content = "Install", Classes = { "el-primary" } };
        _primary.Click += async (_, _) =>
        {
            if (_finished)
            {
                Launch();
                return;
            }

            await InstallAsync();
        };
        _secondary = new Button { Content = "Close", Classes = { "el-secondary" }, IsVisible = false };
        _secondary.Click += (_, _) => Close();

        var close = new Button { Classes = { "el-caption", "el-close" }, Content = CloseMark() };
        close.Click += (_, _) => { if (!_working) Close(); };

        Content = new Border
        {
            Margin = new Thickness(16),
            CornerRadius = new CornerRadius(28),
            Background = Brush("ElCharcoal900Brush"),
            BorderBrush = Brush("ElFrameBrush"),
            BorderThickness = new Thickness(1),
            BoxShadow = (BoxShadows)global::Avalonia.Application.Current!.FindResource("ElShadowWindow")!,
            ClipToBounds = true,
            Child = new DockPanel
            {
                LastChildFill = true,
                Children =
                {
                    Caption(close),
                    Footer(),
                    Body()
                }
            }
        };
    }

    private Control Body()
    {
        var track = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = Brush("ElCharcoal600Brush"),
            Margin = new Thickness(0, 8, 0, 0),
            Child = _fill
        };
        var actions = new StackPanel
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Children = { _primary, _secondary }
        };
        var card = new Panel
        {
            Children =
            {
                new Border { CornerRadius = new CornerRadius(22), Background = Brush("ElCharcoal900Brush") },
                new Border
                {
                    CornerRadius = new CornerRadius(22),
                    Background = Brush("ElGradPanel"),
                    BorderBrush = Brush("ElBorderCardBrush"),
                    BorderThickness = new Thickness(1)
                },
                new StackPanel
                {
                    Margin = new Thickness(22),
                    Spacing = 14,
                    Children =
                    {
                        _heading,
                        _body,
                        _justMe,
                        _everyone,
                        LocationCard(),
                        track,
                        actions
                    }
                }
            }
        };
        DockPanel.SetDock(card, Dock.Top);
        return new Border { Margin = new Thickness(28, 8, 28, 12), Child = card };
    }

    private Control LocationCard()
    {
        return new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 10),
            Background = Brush("ElCharcoal800Brush"),
            BorderBrush = Brush("ElBorderControlBrush"),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "Install location", FontWeight = FontWeight.SemiBold },
                    _path,
                    new StackPanel
                    {
                        Orientation = global::Avalonia.Layout.Orientation.Horizontal,
                        Spacing = 8,
                        Children = { _change, _useDefault }
                    }
                }
            }
        };
    }

    private string CurrentDirectory() => _profile.InstallDirectory(_audience, _customDirectory);

    private void ShowLocation()
    {
        _path.Text = CurrentDirectory();
        _useDefault.IsVisible = _customDirectory is not null;
        var space = SetupRunner.CheckSpace(CurrentDirectory());
        _body.Text = space ?? "Choose who this copy is for, then install.";
    }

    private async Task ChooseLocationAsync()
    {
        if (_working || _finished)
        {
            return;
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose where to install " + _profile.ProductName,
            AllowMultiple = false
        });
        var picked = folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        if (picked is null)
        {
            return;
        }

        var problem = InstallLocation.Validate(picked);
        if (problem is not null)
        {
            _body.Text = problem;
            return;
        }

        _customDirectory = InstallLocation.ForRoot(picked, _profile.PackId);
        ShowLocation();
    }

    private void SetBusy(bool busy)
    {
        _change.IsEnabled = !busy;
        _useDefault.IsEnabled = !busy;
    }

    private Control Caption(Button close)
    {
        var bar = new DockPanel { Margin = new Thickness(8, 8, 8, 0) };
        bar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginMoveDrag(e);
            }
        };
        DockPanel.SetDock(close, Dock.Right);
        bar.Children.Add(close);
        DockPanel.SetDock(bar, Dock.Top);
        return bar;
    }

    private Control Footer()
    {
        var credit = new StackPanel
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            Children =
            {
                new TextBlock
                {
                    Text = _profile.ProductName,
                    FontSize = 11.5,
                    FontWeight = FontWeight.Medium,
                    Foreground = Brush("ElTextMutedBrush")
                },
                new TextBlock
                {
                    Text = "v" + _version,
                    FontSize = 11,
                    FontFamily = Font("ElFontMono"),
                    Foreground = Brush("ElTextMutedBrush")
                },
                new TextBlock
                {
                    Text = "·",
                    FontSize = 11.5,
                    Foreground = Brush("ElTextFaintBrush")
                },
                new TextBlock
                {
                    Text = "by " + _profile.Publisher,
                    FontSize = 11.5,
                    FontWeight = FontWeight.Medium,
                    Foreground = Brush("ElTextMutedBrush")
                }
            }
        };
        DockPanel.SetDock(credit, Dock.Right);
        var bar = new Border
        {
            Height = 28,
            Padding = new Thickness(16, 0),
            BorderBrush = Brush("ElBorderControlBrush"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new DockPanel { LastChildFill = false, Children = { credit } }
        };
        DockPanel.SetDock(bar, Dock.Bottom);
        return bar;
    }

    private async Task InstallAsync()
    {
        if (_working || _finished)
        {
            return;
        }

        var directory = CurrentDirectory();
        var space = SetupRunner.CheckSpace(directory);
        if (space is not null)
        {
            _body.Text = space;
            return;
        }

        _working = true;
        SetBusy(true);
        _primary.IsVisible = false;
        _secondary.IsVisible = false;
        var progress = new Progress<SetupProgress>(Update);
        var custom = _customDirectory;
        var audience = _audience;
        var code = await Task.Run(() => SetupRunner.Run(_profile, audience, custom, relaunch: false, waitForProcessId: null, progress));
        _working = false;
        if (code == 0)
        {
            _finished = true;
            _installedDirectory = directory;
            _heading.Text = _profile.ProductName + " " + _version + " by " + _profile.Publisher;
            _body.Text = audience == InstallAudience.AllUsers ? "Installed for all users." : "Installed for this account.";
            _fill.Width = 400;
            _primary.Content = "Launch";
            _primary.IsVisible = true;
        }
        else
        {
            // Not a dead end: the choices stay open so the user can pick another drive and try again.
            SetBusy(false);
            _body.Text = SetupRunner.LastFailure ?? "Setup stopped.";
            _fill.Width = 0;
            _primary.Content = "Try again";
            _primary.IsVisible = true;
            _secondary.Content = "Close";
            _secondary.IsVisible = true;
        }
    }

    private void Select(InstallAudience audience)
    {
        if (_working || _finished)
        {
            return;
        }

        _audience = audience;
        Paint(_justMe, audience == InstallAudience.CurrentUser);
        Paint(_everyone, audience == InstallAudience.AllUsers);
        ShowLocation();
    }

    private Border ChoiceCard(string title, string detail, bool selected)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(14, 10),
            Background = Brush("ElCharcoal800Brush"),
            Child = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = title, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = detail, FontSize = 12.5, Foreground = Brush("ElTextMutedBrush"), TextWrapping = TextWrapping.Wrap }
                }
            }
        };
        Paint(card, selected);
        return card;
    }

    private void Paint(Border card, bool selected)
    {
        card.BorderThickness = new Thickness(1);
        card.BorderBrush = Brush(selected ? "ElGoldDimBrush" : "ElBorderControlBrush");
    }

    private void Launch()
    {
        var exe = Path.Combine(_installedDirectory ?? CurrentDirectory(), "current", _profile.MainExe);
        if (File.Exists(exe))
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = exe, UseShellExecute = true });
        }

        Close();
    }

    private void Update(SetupProgress progress)
    {
        _body.Text = progress.Status;
        _fill.Width = Math.Clamp(progress.Percent, 0, 100) * 4;
    }

    private static IBrush Brush(string key) => (IBrush)global::Avalonia.Application.Current!.FindResource(key)!;

    private static FontFamily Font(string key) => (FontFamily)global::Avalonia.Application.Current!.FindResource(key)!;

    private static Control CloseMark()
    {
        return new global::Avalonia.Controls.Shapes.Path
        {
            Width = 12,
            Height = 12,
            Stretch = Stretch.Uniform,
            Stroke = Brush("ElTextBrush"),
            StrokeThickness = 1.4,
            StrokeLineCap = PenLineCap.Round,
            Data = Geometry.Parse("M3,3 L11,11 M11,3 L3,11")
        };
    }
}

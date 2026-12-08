using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace AnaDesktopPet
{
    internal static class Palette
    {
        internal static readonly Brush Background = ColorBrush("#111923");
        internal static readonly Brush Panel = ColorBrush("#1A2735");
        internal static readonly Brush Line = ColorBrush("#304659");
        internal static readonly Brush Text = ColorBrush("#F0F5F8");
        internal static readonly Brush Muted = ColorBrush("#AEC4D2");
        internal static readonly Brush Accent = ColorBrush("#ADD9F2");
        internal static readonly Brush Ink = ColorBrush("#122538");

        private static Brush ColorBrush(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }
    }

    internal sealed class SettingsWindow : Window
    {
        private readonly DesktopPet pet;
        private readonly ContentControl pages = new ContentControl();
        private readonly FrameworkElement[] sections = new FrameworkElement[4];
        private readonly Button[] navigation = new Button[4];
        private readonly TextBlock title;
        private readonly TextBlock status;
        private readonly TextBlock visibility;
        private readonly TextBlock keyboardStatus;
        private readonly TextBox greetingLines;
        private readonly Viewbox preview;
        private readonly AnaActor previewActor;
        private readonly Slider size, opacity, figureScale, frameScale;
        private readonly CheckBox topmost, fullscreen, clickThrough, lockPosition, typing, keyLetters, skills, gameKeyboard, idleMotion, reducedMotion, bubbles, shortcut, startup;
        private readonly ComboBox screens;
        private bool loading;
        private readonly ComboBox language;
        private Preferences pendingDefaults;

        internal SettingsWindow(DesktopPet pet)
        {
            this.pet = pet;
            Title = Ui.T("安娜桌宠 · 设置");
            Icon = pet.Character;
            Width = 790;
            Height = 620;
            MinWidth = 665;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Palette.Background;
            Foreground = Palette.Text;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 14;
            UseLayoutRounding = true;

            var layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            layout.ColumnDefinitions.Add(new ColumnDefinition());
            Content = layout;

            var rail = new DockPanel { LastChildFill = true, Margin = new Thickness(18, 20, 18, 20) };
            layout.Children.Add(new Border { Background = Palette.Panel, Child = rail, BorderBrush = Palette.Line, BorderThickness = new Thickness(0, 0, 1, 0) });
            var previewPanel = new StackPanel { Margin = new Thickness(0, 7, 0, 15) };
            var name = Text(Ui.T("安娜桌宠"), 22, Palette.Text);
            name.FontWeight = FontWeights.Bold;
            name.HorizontalAlignment = HorizontalAlignment.Center;
            previewActor = new AnaActor();
            preview = new Viewbox { Child = previewActor, Width = 146, Height = 136, Stretch = Stretch.Uniform, Margin = new Thickness(0, 10, 0, 5) };
            Closed += delegate { previewActor.Stop(); };
            AutomationProperties.SetName(preview, Ui.T("安娜形象预览"));
            visibility = Text("", 12, Palette.Muted);
            visibility.HorizontalAlignment = HorizontalAlignment.Center;
            previewPanel.Children.Add(name);
            previewPanel.Children.Add(preview);
            previewPanel.Children.Add(visibility);
            DockPanel.SetDock(previewPanel, Dock.Top);
            rail.Children.Add(previewPanel);
            var hide = Button(Ui.T("显示 / 隐藏桌宠"), false);
            hide.Click += delegate { pet.ToggleVisibility(); };
            DockPanel.SetDock(hide, Dock.Bottom);
            rail.Children.Add(hide);
            var navPanel = new StackPanel();
            rail.Children.Add(navPanel);
            string[] labels = { Ui.T("外观"), Ui.T("互动"), Ui.T("桌面与启动"), Ui.T("通用") };
            for (int index = 0; index < labels.Length; index++)
            {
                int page = index;
                navigation[index] = Button(labels[index], false);
                navigation[index].HorizontalContentAlignment = HorizontalAlignment.Left;
                navigation[index].Margin = new Thickness(0, 0, 0, 7);
                navigation[index].Click += delegate { SelectPage(page); };
                navPanel.Children.Add(navigation[index]);
            }

            var main = new DockPanel { Margin = new Thickness(26, 20, 26, 20), LastChildFill = true };
            Grid.SetColumn(main, 1);
            layout.Children.Add(main);

            title = Text("", 28, Palette.Text);
            title.FontWeight = FontWeights.Bold;
            title.Margin = new Thickness(0, 0, 0, 14);
            DockPanel.SetDock(title, Dock.Top);
            main.Children.Add(title);

            var footer = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var actions = new DockPanel { LastChildFill = false };
            var save = Button(Ui.T("保存设置"), true);
            save.IsDefault = true;
            save.Click += delegate { Save(); };
            DockPanel.SetDock(save, Dock.Right);
            actions.Children.Add(save);
            var reset = Button(Ui.T("恢复默认值"), false);
            reset.Click += delegate
            {
                pendingDefaults = PreferenceStore.ReadDefaults();
                LoadDraft(pendingDefaults, false);
                status.Text = Ui.T("已恢复默认值。点击「保存设置」应用。");
            };
            DockPanel.SetDock(reset, Dock.Left);
            actions.Children.Add(reset);
            status = Text("", 12, Palette.Accent);
            status.MinHeight = 22;
            status.Margin = new Thickness(0, 5, 0, 0);
            AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
            footer.Children.Add(actions);
            footer.Children.Add(status);
            DockPanel.SetDock(footer, Dock.Bottom);
            main.Children.Add(footer);
            main.Children.Add(pages);

            var appearance = new StackPanel();
            var characterLabel = Text(Ui.T("日系软萌安娜"), 17, Palette.Text);
            characterLabel.FontWeight = FontWeights.SemiBold;
            appearance.Children.Add(Card(characterLabel));
            size = AddSlider(appearance, Ui.T("桌宠尺寸"), 100, 320, 1, " px");
            opacity = AddSlider(appearance, Ui.T("不透明度"), 30, 100, 1, "%");
            figureScale = AddSlider(appearance, Ui.T("人物大小"), 55, 110, 1, "%");
            frameScale = AddSlider(appearance, Ui.T("六边形大小"), 65, 120, 1, "%");
            figureScale.ValueChanged += delegate { RefreshPreview(); };
            frameScale.ValueChanged += delegate { RefreshPreview(); };
            size.ValueChanged += delegate { RefreshPreview(); };
            opacity.ValueChanged += delegate { RefreshPreview(); };
            AddNote(appearance, Ui.T("左侧预览会随设置变化。"));
            sections[0] = Scroll(appearance);

            var interaction = new StackPanel();
            typing = AddOption(interaction, Ui.T("键盘互动"), Ui.T("每按一次换一个键位。停手约 1.2 秒后恢复。"));
            keyLetters = AddOption(interaction, Ui.T("显示字母键"), Ui.T("打字时在键盘对应位置上方显示 A–Z。"));
            skills = AddOption(interaction, Ui.T("全局技能动画"), Ui.T("Q 给激素，E 丢生物手雷，Shift 发睡眠针。"));
            var trySkills = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 8) };
            string[] skillLabels = { Ui.T("试播 Q"), Ui.T("试播 E"), Ui.T("试播 Shift") };
            for (int index = 0; index < skillLabels.Length; index++)
            {
                ActionPose pose = (ActionPose)((int)ActionPose.Nano + index);
                var play = Button(skillLabels[index], false);
                play.Margin = new Thickness(0, 0, 5, 0);
                play.Click += delegate { if (reducedMotion.IsChecked != true) previewActor.Play(pose); };
                trySkills.Children.Add(play);
            }
            interaction.Children.Add(trySkills);
            bubbles = AddOption(interaction, Ui.T("点击对话"), Ui.T("单击安娜时显示一句自定义台词。"));
            var greetingEditor = new StackPanel();
            var greetingHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
            var restoreGreetings = Button(Ui.T("恢复默认台词"), false);
            restoreGreetings.Click += delegate { SetGreetingEditor(PreferenceStore.ReadDefaults().GreetingLines); };
            DockPanel.SetDock(restoreGreetings, Dock.Right);
            greetingHeader.Children.Add(restoreGreetings);
            var greetingLabel = Text(Ui.T("点击台词"), 15, Palette.Text);
            greetingLabel.VerticalAlignment = VerticalAlignment.Center;
            greetingHeader.Children.Add(greetingLabel);
            greetingEditor.Children.Add(greetingHeader);
            greetingLines = new TextBox
            {
                AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 105,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(8, 6, 8, 6),
                Background = Palette.Background, Foreground = Palette.Text, BorderBrush = Palette.Line,
                CaretBrush = Palette.Text, FontSize = 14
            };
            AutomationProperties.SetName(greetingLines, Ui.T("点击台词"));
            greetingEditor.Children.Add(greetingLines);
            AddNote(greetingEditor, Ui.T("一行一句，按顺序轮换。留空并保存会恢复默认台词。"));
            interaction.Children.Add(Card(greetingEditor));

            gameKeyboard = AddOption(interaction, Ui.T("游戏兼容监听"), Ui.T("《守望先锋》在前台时也使用游戏键盘通道。"));
            keyboardStatus = Text("", 12, Palette.Accent);
            keyboardStatus.Margin = new Thickness(0, 0, 0, 8);
            interaction.Children.Add(keyboardStatus);
            RefreshKeyboardStatus();
            if (!DesktopPet.IsElevated())
            {
                var admin = Button(Ui.T("以管理员身份重启桌宠"), false);
                admin.Margin = new Thickness(0, 0, 0, 8);
                admin.Click += delegate
                {
                    string result = pet.RestartAsAdministrator();
                    if (result != null) status.Text = result;
                };
                interaction.Children.Add(admin);
            }
            else AddNote(interaction, Ui.T("桌宠正以管理员权限运行。"));
            idleMotion = AddOption(interaction, Ui.T("待机动画"), Ui.T("空闲时微微侧头。"));
            reducedMotion = AddOption(interaction, Ui.T("减少动态效果"), Ui.T("暂停待机和互动动画。"));
            reducedMotion.Checked += delegate { RefreshMotionOptions(); };
            reducedMotion.Unchecked += delegate { RefreshMotionOptions(); };
            sections[1] = Scroll(interaction);

            var desktop = new StackPanel();
            topmost = AddOption(desktop, Ui.T("始终置顶"), null);
            fullscreen = AddOption(desktop, Ui.T("全屏兼容"), Ui.T("无边框全屏时恢复置顶，并为 Q、E、Shift 启用备用检测。"));
            clickThrough = AddOption(desktop, Ui.T("点击穿透"), Ui.T("点按会传给下方窗口。通过托盘图标恢复互动。"));
            lockPosition = AddOption(desktop, Ui.T("锁定位置"), null);
            shortcut = AddOption(desktop, Ui.T("全局快捷键"), Ui.T("Ctrl + Alt + F10 显示或隐藏桌宠。"));
            startup = AddOption(desktop, Ui.T("登录 Windows 后启动"), null);
            var monitor = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 8, 0, 0) };
            var move = Button(Ui.T("移至右下角"), false);
            DockPanel.SetDock(move, Dock.Right);
            move.Margin = new Thickness(10, 0, 0, 0);
            monitor.Children.Add(move);
            screens = new ComboBox { MinHeight = 34, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(8, 2, 8, 2) };
            AutomationProperties.SetName(screens, Ui.T("目标屏幕"));
            monitor.Children.Add(screens);
            move.Click += delegate
            {
                var selected = screens.SelectedItem as MonitorChoice;
                if (selected != null) pet.ResetPosition(selected.Screen);
                RefreshScreens();
            };
            desktop.Children.Add(monitor);
            sections[2] = Scroll(desktop);

            var general = new StackPanel();
            var locale = new StackPanel();
            locale.Children.Add(Text(Ui.T("界面语言"), 15, Palette.Text));
            language = new ComboBox { ItemsSource = Ui.Names, MinHeight = 34, Margin = new Thickness(0, 7, 0, 0) };
            AutomationProperties.SetName(language, Ui.T("界面语言"));
            locale.Children.Add(language);
            AddNote(locale, Ui.T("保存设置后切换语言。"));
            general.Children.Add(Card(locale));
            var updates = new StackPanel();
            var updateResult = Text(String.Format(Ui.T("当前版本 {0}"), ReleaseUpdates.Current), 13, Palette.Muted);
            updateResult.Margin = new Thickness(0, 10, 0, 8);
            updates.Children.Add(updateResult);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            var check = Button(Ui.T("检查更新"), true);
            var open = Button(Ui.T("打开发布页"), false);
            open.Margin = new Thickness(6, 0, 0, 0);
            open.Visibility = Visibility.Collapsed;
            string releasePage = null;
            check.Click += async delegate
            {
                open.Visibility = Visibility.Collapsed;
                string repo = ReleaseUpdates.PublishedRepository;
                if (repo == null) { updateResult.Text = Ui.T("更新服务尚未配置。"); return; }
                check.IsEnabled = false;
                updateResult.Text = Ui.T("正在检查…");
                try
                {
                    Version latest = await System.Threading.Tasks.Task.Run(() => ReleaseUpdates.Check(repo));
                    if (latest == null) updateResult.Text = Ui.T("发布标签需要使用 v1.0.18 这样的版本号。");
                    else if (latest <= ReleaseUpdates.Current) updateResult.Text = Ui.T("当前已是最新版本。");
                    else
                    {
                        updateResult.Text = String.Format(Ui.T("发现新版本 {0}"), latest);
                        releasePage = "https://github.com/" + repo + "/releases/latest";
                        open.Visibility = Visibility.Visible;
                    }
                }
                catch (System.Net.WebException error)
                {
                    var response = error.Response as System.Net.HttpWebResponse;
                    updateResult.Text = response != null && response.StatusCode == System.Net.HttpStatusCode.NotFound
                        ? Ui.T("未找到公开仓库或正式版本。") : Ui.T("检查更新失败，请稍后重试。");
                    if (response != null) response.Dispose();
                }
                catch (InvalidOperationException) { updateResult.Text = Ui.T("检查更新失败，请稍后重试。"); }
                catch (ArgumentException) { updateResult.Text = Ui.T("检查更新失败，请稍后重试。"); }
                finally { check.IsEnabled = true; }
            };
            open.Click += delegate
            {
                try { System.Diagnostics.Process.Start(releasePage); }
                catch (System.ComponentModel.Win32Exception) { updateResult.Text = releasePage; }
            };
            buttons.Children.Add(check);
            buttons.Children.Add(open);
            updates.Children.Add(buttons);
            general.Children.Add(Card(updates));
            sections[3] = Scroll(general);

            LoadDraft(pet.Settings, DesktopPet.ReadStartup());
            if (pet.Settings.Shortcut && !pet.ShortcutAvailable)
                status.Text = Ui.T("Ctrl + Alt + F10 当前不可用，仍可通过托盘控制桌宠。");
            RefreshVisibility();
            SelectPage(0);
        }

        private void SelectPage(int page)
        {
            title.Text = (string)navigation[page].Content;
            pages.Content = sections[page];
            for (int index = 0; index < navigation.Length; index++)
            {
                navigation[index].Background = page == index ? Palette.Accent : Palette.Panel;
                navigation[index].Foreground = page == index ? Palette.Ink : Palette.Text;
                navigation[index].FontWeight = page == index ? FontWeights.Bold : FontWeights.Normal;
            }
            if (page == 2) RefreshScreens();
        }

        private void RefreshScreens()
        {
            string selected = screens.SelectedItem is MonitorChoice ? ((MonitorChoice)screens.SelectedItem).Screen.DeviceName : "";
            screens.Items.Clear();
            foreach (Forms.Screen screen in Forms.Screen.AllScreens)
            {
                var option = new MonitorChoice(screen, screens.Items.Count + 1);
                screens.Items.Add(option);
                if (screen.DeviceName == selected) screens.SelectedItem = option;
            }
            if (screens.SelectedIndex == -1 && screens.Items.Count > 0) screens.SelectedIndex = 0;
        }

        private sealed class MonitorChoice
        {
            internal readonly Forms.Screen Screen;
            private readonly int index;
            internal MonitorChoice(Forms.Screen screen, int index) { Screen = screen; this.index = index; }
            public override string ToString()
            {
                return String.Format(Ui.T("屏幕 {0} · {1} × {2}{3}"), index, Screen.Bounds.Width, Screen.Bounds.Height, Screen.Primary ? Ui.T(" · 主屏") : "");
            }
        }

        internal void RefreshVisibility()
        {
            visibility.Text = pet.Settings.Hidden ? Ui.T("桌宠已隐藏") : Ui.T("桌宠正在显示");
        }

        internal void RefreshKeyboardStatus()
        {
            keyboardStatus.Text = pet.LatestSkillInput ?? Ui.T("等待接收 Q、E 或 Shift");
        }

        private void RefreshPreview()
        {
            if (loading || size == null || opacity == null || figureScale == null || frameScale == null) return;
            previewActor.SetProportions((int)figureScale.Value, (int)frameScale.Value);
            preview.Opacity = opacity.Value / 100;
            preview.LayoutTransform = new ScaleTransform(0.55 + size.Value / 580.0, 0.55 + size.Value / 580.0);
        }

        private void RefreshMotionOptions()
        {
            if (typing == null || idleMotion == null || reducedMotion == null) return;
            typing.IsEnabled = skills.IsEnabled = idleMotion.IsEnabled = gameKeyboard.IsEnabled = reducedMotion.IsChecked != true;
            if (reducedMotion.IsChecked == true) previewActor.Stop();
        }

        private void LoadDraft(Preferences settings, bool launch)
        {
            loading = true;
            language.SelectedIndex = Array.IndexOf(Ui.Codes, Ui.Normalize(settings.InterfaceLanguage));
            size.Value = settings.Size;
            figureScale.Value = settings.FigureScale;
            frameScale.Value = settings.FrameScale;
            opacity.Value = settings.Opacity;
            topmost.IsChecked = settings.Topmost;
            fullscreen.IsChecked = settings.Fullscreen;
            clickThrough.IsChecked = settings.ClickThrough;
            lockPosition.IsChecked = settings.LockPosition;
            typing.IsChecked = settings.Typing;
            keyLetters.IsChecked = settings.ShowKeyLetters;
            skills.IsChecked = settings.Skills;
            gameKeyboard.IsChecked = settings.GameKeyboard;
            idleMotion.IsChecked = settings.IdleMotion;
            reducedMotion.IsChecked = settings.ReducedMotion;
            bubbles.IsChecked = settings.Bubbles;
            SetGreetingEditor(settings.GreetingLines);
            shortcut.IsChecked = settings.Shortcut;
            startup.IsChecked = launch;
            loading = false;
            RefreshPreview();
            RefreshMotionOptions();
        }

        private void SetGreetingEditor(string[] lines)
        {
            greetingLines.Text = String.Join(Environment.NewLine, lines);
        }

        private void Save()
        {
            var draft = new Preferences
            {
                InterfaceLanguage = Ui.Codes[language.SelectedIndex],
                Size = (int)size.Value,
                FigureScale = (int)figureScale.Value,
                FrameScale = (int)frameScale.Value,
                Opacity = (int)opacity.Value,
                Topmost = topmost.IsChecked == true,
                Fullscreen = fullscreen.IsChecked == true,
                ClickThrough = clickThrough.IsChecked == true,
                LockPosition = lockPosition.IsChecked == true,
                Typing = typing.IsChecked == true,
                ShowKeyLetters = keyLetters.IsChecked == true,
                Skills = skills.IsChecked == true,
                GameKeyboard = gameKeyboard.IsChecked == true,
                IdleMotion = idleMotion.IsChecked == true,
                ReducedMotion = reducedMotion.IsChecked == true,
                Bubbles = bubbles.IsChecked == true,
                GreetingLines = greetingLines.Text.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None),
                Shortcut = shortcut.IsChecked == true
            };
            try
            {
                if (pendingDefaults != null)
                {
                    draft.HasPosition = pendingDefaults.HasPosition;
                    draft.X = pendingDefaults.X;
                    draft.Y = pendingDefaults.Y;
                }
                bool languageChanged = pet.Settings.InterfaceLanguage != draft.InterfaceLanguage;
                status.Text = pet.Apply(draft, startup.IsChecked == true, pendingDefaults != null);
                if (languageChanged) { Close(); pet.ShowSettings(); return; }
                pendingDefaults = null;
                SetGreetingEditor(pet.Settings.GreetingLines);
            }
            catch (IOException) { status.Text = Ui.T("保存失败，请检查本地配置文件后重试。"); }
            catch (UnauthorizedAccessException) { status.Text = Ui.T("保存失败，Windows 拒绝了配置写入。"); }
            catch (System.Security.SecurityException) { status.Text = Ui.T("保存失败，Windows 拒绝了配置写入。"); }
        }

        private static ScrollViewer Scroll(FrameworkElement content)
        {
            return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 5, 0) };
        }

        private static TextBlock Text(string text, double size, Brush color)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = color, TextWrapping = TextWrapping.Wrap };
        }

        private static Button Button(string label, bool prominent)
        {
            var button = new Button
            {
                Content = label, Background = prominent ? Palette.Accent : Palette.Panel, Foreground = prominent ? Palette.Ink : Palette.Text,
                BorderBrush = Palette.Line, BorderThickness = new Thickness(1), Padding = new Thickness(13, 7, 13, 7),
                MinHeight = 35, Cursor = System.Windows.Input.Cursors.Hand
            };
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetBinding(ContentPresenter.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            presenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty, new System.Windows.Data.Binding("HorizontalContentAlignment") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);
            var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82));
            template.Triggers.Add(hover);
            button.Template = template;
            return button;
        }

        private static Border Card(UIElement child)
        {
            return new Border
            {
                Child = child, Padding = new Thickness(13, 9, 13, 9), Background = Palette.Panel, CornerRadius = new CornerRadius(10),
                BorderBrush = Palette.Line, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 7)
            };
        }

        private static CheckBox AddOption(Panel parent, string label, string detail)
        {
            var content = new StackPanel { Margin = new Thickness(4, 0, 0, 0) };
            content.Children.Add(Text(label, 14, Palette.Text));
            if (detail != null)
            {
                var note = Text(detail, 12, Palette.Muted);
                note.Margin = new Thickness(0, 3, 0, 0);
                content.Children.Add(note);
            }
            var option = new CheckBox { Content = content, VerticalContentAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(option, label);
            parent.Children.Add(Card(option));
            return option;
        }

        private static Slider AddSlider(Panel parent, string label, int min, int max, int tick, string unit)
        {
            var panel = new StackPanel();
            var heading = new DockPanel();
            var value = Text("", 13, Palette.Accent);
            DockPanel.SetDock(value, Dock.Right);
            heading.Children.Add(value);
            heading.Children.Add(Text(label, 14, Palette.Text));
            panel.Children.Add(heading);
            var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = tick, SmallChange = tick, LargeChange = tick, IsSnapToTickEnabled = true, IsMoveToPointEnabled = true, Margin = new Thickness(0, 9, 0, 0) };
            AutomationProperties.SetName(slider, label);
            slider.ValueChanged += delegate { value.Text = ((int)slider.Value).ToString() + unit; };
            panel.Children.Add(slider);
            parent.Children.Add(Card(panel));
            return slider;
        }

        private static void AddNote(Panel parent, string message)
        {
            var note = Text(message, 12, Palette.Muted);
            note.Margin = new Thickness(0, 6, 0, 0);
            parent.Children.Add(note);
        }

        internal void VerifyAndCapture(string folder)
        {
            LoadDraft(new Preferences { Size = 215, FigureScale = 85, FrameScale = 110, Opacity = 85, ShowKeyLetters = true, ClickThrough = true, LockPosition = true }, false);
            greetingLines.Text = "  新台词一  \r\n\r\n新台词二";
            Save();
            if (pet.Settings.GreetingLines.Length != 2 || pet.Settings.GreetingLines[0] != "新台词一" || pet.Settings.GreetingLines[1] != "新台词二")
                throw new InvalidOperationException("The greeting editor did not save normalized lines.");
            if (pet.Settings.Size != 215 || pet.Settings.Opacity != 85 || !pet.Settings.ClickThrough || !pet.Settings.LockPosition)
                throw new InvalidOperationException("Settings controls did not apply.");
            for (int i = 0; i < sections.Length; i++)
            {
                SelectPage(i);
                UpdateLayout();
                var surface = (FrameworkElement)Content;
                var preview = new RenderTargetBitmap((int)surface.ActualWidth, (int)surface.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                preview.Render(surface);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(preview));
                using (var stream = File.Create(Path.Combine(folder, "settings-" + i + ".png"))) encoder.Save(stream);
            }
        }
    }

    internal static class SmokeTest
    {
        private static void VerifyGreetings(DesktopPet pet, PreferenceStore store, string folder)
        {
            if (ReleaseUpdates.Repository("https://github.com/octocat/Hello-World.git") != "octocat/Hello-World" ||
                ReleaseUpdates.Repository("https://example.com/octocat/Hello-World") != null ||
                ReleaseUpdates.ReadRelease("{\"tag_name\":\"v1.0.19\"}") != new Version(1, 0, 19) ||
                ReleaseUpdates.ReadReleasePage(new Uri("https://github.com/octocat/Hello-World/releases/tag/v1.0.19")) != new Version(1, 0, 19))
                throw new InvalidOperationException("GitHub release parsing failed.");
            Ui.Set("ja");
            if (Ui.T("通用") != "一般") throw new InvalidOperationException("Japanese translation did not load.");
            Ui.Set(pet.Settings.InterfaceLanguage);
            var oldFolder = Path.Combine(folder, "old-config");
            Directory.CreateDirectory(oldFolder);
            File.WriteAllText(Path.Combine(oldFolder, "settings.xml"), "<Preferences><Size>180</Size></Preferences>");
            if (new PreferenceStore(oldFolder).Load().GreetingLines.Length != Preferences.DefaultGreetingLines().Length)
                throw new InvalidOperationException("Old settings did not gain default greetings.");
            var saved = store.Load().GreetingLines;
            if (saved.Length != 2 || saved[0] != "新台词一" || saved[1] != "新台词二")
                throw new InvalidOperationException("Edited greetings did not survive serialization.");
            foreach (var next in new[] { "新台词一", "新台词二", "新台词一" })
            {
                pet.Greet();
                if (pet.VisibleGreeting != next)
                    throw new InvalidOperationException("The click greeting did not rotate in order.");
            }
            var blank = new Preferences { GreetingLines = new[] { " " } };
            blank.Normalize();
            if (blank.GreetingLines[0] != Preferences.DefaultGreetingLines()[0])
                throw new InvalidOperationException("Blank greetings did not reset to defaults.");
        }

        internal static void Attach(DesktopPet pet, PreferenceStore store, string folder)
        {
            pet.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate
            {
                try
                {
                    var handle = new System.Windows.Interop.WindowInteropHelper(pet).Handle;
                    if (!pet.IsVisible || !pet.Topmost || pet.Character.PixelWidth < 128)
                        throw new InvalidOperationException("Desktop pet did not initialize.");
                    Native.Rect bounds;
                    Native.GetWindowRect(handle, out bounds);
                    if (!Forms.Screen.PrimaryScreen.WorkingArea.Contains(new System.Drawing.Point(bounds.Left, bounds.Top)))
                        throw new InvalidOperationException("Desktop pet appeared outside the working area.");

                    var defaults = PreferenceStore.ReadDefaults();
                    if (!defaults.HasPosition || pet.Settings.X != defaults.X || pet.Settings.Y != defaults.Y ||
                        pet.Settings.Size != defaults.Size || pet.Settings.FrameScale != defaults.FrameScale)
                        throw new InvalidOperationException("Fresh profile did not load the packaged defaults.");
                    var settings = new SettingsWindow(pet);
                    settings.Show();
                    settings.VerifyAndCapture(folder);
                    settings.Close();
                    SpriteChecks.Verify(pet, folder);
                    VerifyGreetings(pet, store, folder);
                    pet.ToggleVisibility();
                    if (pet.IsVisible || !store.Load().Hidden)
                        throw new InvalidOperationException("Hiding did not persist.");
                    pet.ToggleVisibility();
                    var saved = store.Load();
                    if (!pet.IsVisible || saved.Hidden || !saved.ShowKeyLetters || saved.Size != 215 || saved.FigureScale != 85 || saved.FrameScale != 110 || !saved.HasPosition || (Native.GetWindowLong(handle, -20) & 0x20) == 0)
                        throw new InvalidOperationException("Window style or preferences did not persist.");
                    File.WriteAllText(Path.Combine(folder, "passed.txt"), "Window, selected character, greeting editing, rotation and persistence, Windows keyboard observer, DirectInput keyboard setup, four typing frames and hold, pose routing, fullscreen input fallback, borderless z-order, click-through style and visibility passed.");
                    pet.Quit();
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(folder, "error.txt"), error.ToString());
                    Application.Current.Shutdown(1);
                }
            }));
        }
    }
}




using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace ListCleaner
{
    public class ExclusionWindow : Window
    {
        private readonly AppConfig _config;
        private readonly bool _darkMode;
        private ListBox _listBox;
        private ComboBox _processCombo;
        private TextBox _customTextBox;
        private Button _addBtn;
        private Button _removeBtn;

        public ExclusionWindow(AppConfig config, bool darkMode)
        {
            _config = config;
            _darkMode = darkMode;

            Title = "Exclusion List — List Cleaner";
            Width = 460;
            Height = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Segoe UI");

            BuildUi();
            SourceInitialized += delegate(object s, EventArgs e)
            {
                NativeMethods.SetWindowDarkTitleBar(new WindowInteropHelper(this).Handle, _darkMode);
            };

            RefreshProcessList();
            RefreshExclusionList();
        }

        private Brush B(string hex)
        {
            return (Brush)new BrushConverter().ConvertFromString(hex);
        }

        private void BuildUi()
        {
            Brush bg = _darkMode ? B("#0B1120") : B("#F1F5F9");
            Brush cardBg = _darkMode ? B("#131C2E") : B("#FFFFFF");
            Brush border = _darkMode ? B("#243044") : B("#CBD5E1");
            Brush textPrimary = _darkMode ? B("#F1F5F9") : B("#0F172A");
            Brush textMuted = _darkMode ? B("#94A3B8") : B("#64748B");
            Brush inputBg = _darkMode ? B("#0F172A") : B("#F8FAFC");
            Brush accent = B("#06B6D4");
            Brush danger = B("#F43F5E");

            Background = bg;

            Grid root = new Grid();
            root.Margin = new Thickness(18);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header
            StackPanel header = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            header.Children.Add(new TextBlock
            {
                Text = "Exclusion List",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary
            });
            header.Children.Add(new TextBlock
            {
                Text = "Auto-purge pauses while any listed process is running.",
                FontSize = 12,
                Foreground = textMuted,
                Margin = new Thickness(0, 3, 0, 0)
            });
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // List Card
            Border listBorder = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6),
                Margin = new Thickness(0, 0, 0, 12)
            };
            _listBox = new ListBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = textPrimary,
                FontSize = 13
            };
            listBorder.Child = _listBox;
            Grid.SetRow(listBorder, 1);
            root.Children.Add(listBorder);

            // Add Controls Card
            Border addCard = new Border
            {
                Background = cardBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel addStack = new StackPanel();
            addStack.Children.Add(new TextBlock
            {
                Text = "Add running process or type name (e.g. game.exe)",
                FontSize = 11,
                Foreground = textMuted,
                Margin = new Thickness(0, 0, 0, 6)
            });

            Grid comboRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            comboRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            comboRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _processCombo = new ComboBox
            {
                Height = 30,
                FontSize = 12,
                Margin = new Thickness(0, 0, 8, 0)
            };
            _processCombo.SelectionChanged += delegate(object s, SelectionChangedEventArgs e)
            {
                if (_processCombo.SelectedItem != null)
                    _customTextBox.Text = _processCombo.SelectedItem.ToString();
            };
            Grid.SetColumn(_processCombo, 0);
            comboRow.Children.Add(_processCombo);

            Button refreshBtn = MakeButton("Refresh", _darkMode ? "#1E293B" : "#E2E8F0", textPrimary, 72, 30);
            refreshBtn.Click += delegate { RefreshProcessList(); };
            Grid.SetColumn(refreshBtn, 1);
            comboRow.Children.Add(refreshBtn);
            addStack.Children.Add(comboRow);

            Grid inputRow = new Grid();
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _customTextBox = new TextBox
            {
                Height = 32,
                FontSize = 13,
                Padding = new Thickness(8, 5, 8, 5),
                Background = inputBg,
                Foreground = textPrimary,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CaretBrush = textPrimary,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_customTextBox, 0);
            inputRow.Children.Add(_customTextBox);

            _addBtn = MakeButton("Add", accent.ToString(), Brushes.White, 72, 32);
            _addBtn.Click += OnAddClick;
            Grid.SetColumn(_addBtn, 1);
            inputRow.Children.Add(_addBtn);
            addStack.Children.Add(inputRow);

            addCard.Child = addStack;
            Grid.SetRow(addCard, 2);
            root.Children.Add(addCard);

            // Footer Buttons
            Grid footer = new Grid();
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _removeBtn = MakeButton("Remove Selected", danger.ToString(), Brushes.White, 130, 34);
            _removeBtn.Click += OnRemoveClick;
            Grid.SetColumn(_removeBtn, 0);
            footer.Children.Add(_removeBtn);

            Button closeBtn = MakeButton("Done", _darkMode ? "#1E293B" : "#E2E8F0", textPrimary, 90, 34);
            closeBtn.Click += delegate { Close(); };
            Grid.SetColumn(closeBtn, 2);
            footer.Children.Add(closeBtn);

            Grid.SetRow(footer, 3);
            root.Children.Add(footer);

            Content = root;
        }

        private Button MakeButton(string text, string bgHex, Brush fg, double width, double height)
        {
            Button btn = new Button
            {
                Content = text,
                Width = width,
                Height = height,
                Background = B(bgHex),
                Foreground = fg,
                BorderThickness = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Cursor = System.Windows.Input.Cursors.Hand
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);
            tpl.VisualTree = border;
            btn.Template = tpl;
            return btn;
        }

        private void RefreshProcessList()
        {
            _processCombo.Items.Clear();
            List<string> procs = NativeMethods.GetRunningProcessNames();
            for (int i = 0; i < procs.Count; i++)
                _processCombo.Items.Add(procs[i]);
        }

        private void RefreshExclusionList()
        {
            _listBox.Items.Clear();
            if (_config.ExclusionList == null) return;
            for (int i = 0; i < _config.ExclusionList.Count; i++)
                _listBox.Items.Add(_config.ExclusionList[i]);
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            string name = (_customTextBox.Text ?? "").Trim();
            if (name.Length == 0) return;

            if (_config.ExclusionList == null)
                _config.ExclusionList = new List<string>();

            bool exists = false;
            for (int i = 0; i < _config.ExclusionList.Count; i++)
            {
                if (string.Equals(_config.ExclusionList[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                _config.ExclusionList.Add(name);
                ConfigManager.Save(_config);
                RefreshExclusionList();
            }
            _customTextBox.Text = "";
        }

        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (_listBox.SelectedItem == null) return;
            string selected = _listBox.SelectedItem.ToString();
            for (int i = _config.ExclusionList.Count - 1; i >= 0; i--)
            {
                if (string.Equals(_config.ExclusionList[i], selected, StringComparison.OrdinalIgnoreCase))
                    _config.ExclusionList.RemoveAt(i);
            }
            ConfigManager.Save(_config);
            RefreshExclusionList();
        }
    }
}

// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Text.RegularExpressions;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Shapes;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

using CalculatorApp.Common;
using CalculatorApp.ViewModel.Common;

namespace CalculatorApp
{
    /// <summary>
    /// Age, discount, BMI, loan, investment and tax calculators.
    /// Every page is a list of inputs followed by results, so the UI is built in code.
    /// </summary>
    public sealed class EverydayCalculator : UserControl
    {
        private const double TypicalResultsHeight = 360;

        private readonly Dictionary<ViewMode, UIElement> m_pages = new Dictionary<ViewMode, UIElement>();
        private readonly Dictionary<ViewMode, Control> m_firstInputs = new Dictionary<ViewMode, Control>();
        private readonly ScrollViewer m_scroller = new ScrollViewer();
        private ViewMode m_mode = ViewMode.None;
        private double m_width = 480;
        private double m_height;

        public EverydayCalculator()
        {
            // The top margin keeps the content below the mode header.
            m_scroller.Margin = new Thickness(0, 48, 0, 0);
            SizeChanged += OnControlSizeChanged;
            Content = m_scroller;
        }

        public void SetMode(ViewMode mode)
        {
            if (!m_pages.TryGetValue(mode, out var page))
            {
                page = CreatePage(mode);
                m_pages[mode] = page;
            }
            m_mode = mode;
            m_scroller.Content = page;
            Arrange((Grid)page);
            m_scroller.ChangeView(null, 0, null, true);
        }

        public void SetDefaultFocus()
        {
            if (m_firstInputs.TryGetValue(m_mode, out var input))
            {
                input.Focus(FocusState.Programmatic);
            }
        }

        private UIElement CreatePage(ViewMode mode)
        {
            var inputs = new StackPanel { Spacing = 12 };
            var results = new StackPanel { Spacing = 8 };

            switch (mode)
            {
                case ViewMode.Age: BuildAge(mode, inputs, results); break;
                case ViewMode.Discount: BuildDiscount(mode, inputs, results); break;
                case ViewMode.Bmi: BuildBmi(mode, inputs, results); break;
                case ViewMode.Loan: BuildLoan(mode, inputs, results); break;
                case ViewMode.Investment: BuildInvestment(mode, inputs, results); break;
                case ViewMode.Vat: BuildTax(mode, inputs, results); break;
                case ViewMode.Percent: BuildPercent(mode, inputs, results); break;
                case ViewMode.Split: BuildSplit(mode, inputs, results); break;
                case ViewMode.Numeral: BuildNumeral(mode, inputs, results); break;
                case ViewMode.Fuel: BuildFuel(mode, inputs, results); break;
                case ViewMode.Fraction: BuildSchool(mode, inputs, results, SchoolMath.Fractions); break;
                case ViewMode.Algebra: BuildSchool(mode, inputs, results, SchoolMath.Algebra); break;
                case ViewMode.Geometry: BuildSchool(mode, inputs, results, SchoolMath.Geometry); break;
                case ViewMode.Trigonometry: BuildSchool(mode, inputs, results, SchoolMath.Trigonometry); break;
                case ViewMode.Calculus: BuildSchool(mode, inputs, results, SchoolMath.Calculus); break;
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }

            // Subscribed after the page's own handlers, so the results are already up to date.
            // School pages keep their fields per task and write to the journal themselves.
            bool school = NavCategoryStates.GetGroupType(mode) == CategoryGroupType.School;
            foreach (var input in school ? new List<UIElement>() : new List<UIElement>(inputs.Children))
            {
                if (input is TextBox text) text.TextChanged += (s, e) => Record(mode, inputs, results);
                else if (input is ComboBox combo) combo.SelectionChanged += (s, e) => Record(mode, inputs, results);
                else if (input is CalendarDatePicker date) date.DateChanged += (s, e) => Record(mode, inputs, results);
            }

            var card = new Border
            {
                Child = results,
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                BorderBrush = (Brush)Application.Current.Resources["SystemControlForegroundBaseLowBrush"],
                VerticalAlignment = VerticalAlignment.Top
            };

            var panel = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(16, 8, 16, 24),
                ColumnSpacing = 24,
                RowSpacing = 16
            };
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            panel.ColumnDefinitions.Add(new ColumnDefinition());
            panel.Children.Add(inputs);
            panel.Children.Add(card);
            // The inputs get their height after the first layout pass.
            inputs.VerticalAlignment = VerticalAlignment.Top;
            inputs.SizeChanged += (s, e) => Arrange(panel);
            Arrange(panel);
            return panel;
        }

        private void Record(ViewMode mode, Panel inputs, Panel results)
        {
            var given = new List<string>();
            foreach (var input in inputs.Children)
            {
                if (input is TextBox text && text.Text.Length > 0) given.Add(text.Header + ": " + text.Text);
                else if (input is ComboBox combo) given.Add(combo.Header + ": " + combo.SelectedItem);
                else if (input is CalendarDatePicker date && date.Date != null)
                {
                    given.Add(date.Header + ": " + date.Date.Value.ToString("d", CultureInfo.CurrentCulture));
                }
            }

            // Result rows are panels; a page without them only shows a message.
            var found = new List<string>();
            foreach (var row in results.Children)
            {
                if (row is StackPanel panel && panel.Children.Count == 2)
                {
                    found.Add(((TextBlock)panel.Children[0]).Text + ": " + ((TextBlock)panel.Children[1]).Text);
                }
            }

            if (found.Count > 0 && mode == m_mode)
            {
                string title = NavCategoryStates.GetNameResourceKey(mode);
                Journal.Propose(Text(title), title, string.Join("\n", given), string.Join("\n", found));
            }
        }

        // A page of school tasks: the list of tasks, the fields of the chosen one and the answer.
        private void BuildSchool(ViewMode mode, Panel inputs, Panel results, SchoolTool[] tools)
        {
            var task = new ComboBox { Header = Text("School_Task"), HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetAutomationId(task, "SchoolTask");
            inputs.Children.Add(task);
            // Only the chosen task's fields are in the tree: hidden ones would still take up spacing.
            var panels = new StackPanel[tools.Length];
            var host = new Border();
            var fields = new TextBox[tools.Length][];

            void Update(bool record)
            {
                int index = Math.Max(0, task.SelectedIndex);
                var tool = tools[index];
                results.Children.Clear();

                var values = new string[tool.Fields.Length];
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = fields[index][i].Text;
                    if (string.IsNullOrWhiteSpace(values[i]))
                    {
                        Message(results, "Everyday_EnterValues");
                        return;
                    }
                }

                var rows = tool.Solve(values);
                if (rows == null)
                {
                    Message(results, "Everyday_Invalid");
                    return;
                }

                var found = new List<string>();
                foreach (var row in rows)
                {
                    string value = Localized(row.Value);
                    Result(results, row.Label.StartsWith("School_", StringComparison.Ordinal) ? row.Label : "", value, Localized(row.Label));
                    found.Add(Localized(row.Label) + ": " + value);
                    if (mode == ViewMode.Fraction)
                    {
                        // The row just added gets its plain "1/2" text redrawn as stacked fractions.
                        var shown = (StackPanel)results.Children[results.Children.Count - 1];
                        shown.Children[1] = Stacked(value, Localized(row.Label) + ": " + value);
                    }
                }

                if (record && mode == m_mode)
                {
                    var given = new List<string>();
                    for (int i = 0; i < values.Length; i++)
                    {
                        given.Add(Localized(tool.Fields[i]) + ": " + values[i]);
                    }
                    Journal.Propose(Text("School_Tool_" + tool.Id), mode + tool.Id,
                        string.Join("\n", given), string.Join("\n", found));
                }
            }

            Control firstCell = null;
            for (int t = 0; t < tools.Length; t++)
            {
                task.Items.Add(Text("School_Tool_" + tools[t].Id));
                var panel = new StackPanel { Spacing = 12 };
                panels[t] = panel;
                fields[t] = new TextBox[tools[t].Fields.Length];
                for (int i = 0; i < fields[t].Length; i++)
                {
                    var box = new TextBox
                    {
                        Header = Localized(tools[t].Fields[i]),
                        PlaceholderText = tools[t].Examples[i],
                        MaxLength = 200,
                        IsSpellCheckEnabled = false,
                        IsTextPredictionEnabled = false
                    };
                    box.TextChanged += (s, e) => Update(true);
                    fields[t][i] = box;
                    if (mode == ViewMode.Fraction)
                    {
                        // The box only carries the text to the solver; the pupil fills in cells.
                        panel.Children.Add(FractionInput(box, tools[t].Id == "Expression", () => Update(true), out var first));
                        if (t == 0 && i == 0)
                        {
                            firstCell = first;
                        }
                    }
                    else
                    {
                        panel.Children.Add(box);
                    }
                }
            }
            host.Child = panels[0];
            inputs.Children.Add(host);

            task.SelectedIndex = 0;
            task.SelectionChanged += (s, e) =>
            {
                host.Child = panels[Math.Max(0, task.SelectedIndex)];
                Update(false);
            };
            m_firstInputs[mode] = firstCell ?? fields[0][0];
            Update(false);
        }

        private static string Localized(string text) =>
            text.StartsWith("School_", StringComparison.Ordinal) ? Text(text) : text;

        // The width comes from the control itself, so it follows every window resize.
        private void OnControlSizeChanged(object sender, SizeChangedEventArgs e)
        {
            m_width = e.NewSize.Width;
            m_height = e.NewSize.Height - m_scroller.Margin.Top;
            if (m_scroller.Content is Grid panel)
            {
                Arrange(panel);
            }
        }

        private void Arrange(Grid panel)
        {
            double available = Math.Max(0, m_width - 32);
            bool wide = available >= 640;
            panel.Width = Math.Min(available, wide ? 840 : 480);
            panel.ColumnDefinitions[1].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            panel.ColumnSpacing = wide ? 24 : 0;

            var card = (FrameworkElement)panel.Children[1];
            Grid.SetColumn(card, wide ? 1 : 0);
            Grid.SetRow(card, wide ? 0 : 1);

            // Centre the page vertically using a typical result height rather than the
            // current one, so the inputs do not jump while the results appear.
            double inputs = ((FrameworkElement)panel.Children[0]).ActualHeight;
            double content = wide ? Math.Max(inputs, TypicalResultsHeight) : inputs + 16 + TypicalResultsHeight;
            panel.VerticalAlignment = VerticalAlignment.Top;
            panel.Margin = new Thickness(16, Math.Max(8, (m_height - content) / 2), 16, 24);
        }

        private void BuildAge(ViewMode mode, Panel inputs, Panel results)
        {
            var birth = DateInput(inputs, "Everyday_BirthDate", null);
            var asOf = DateInput(inputs, "Everyday_AsOfDate", DateTimeOffset.Now);
            m_firstInputs[mode] = birth;

            void Update()
            {
                results.Children.Clear();
                if (birth.Date == null || asOf.Date == null)
                {
                    Message(results, "Everyday_EnterValues");
                    return;
                }

                DateTime from = birth.Date.Value.Date;
                DateTime to = asOf.Date.Value.Date;
                if (from > to)
                {
                    Message(results, "Everyday_Invalid");
                    return;
                }

                var age = EverydayMath.Difference(from, to);
                DateTime next = EverydayMath.NextBirthday(from, to);
                var until = EverydayMath.Difference(to, next);
                int days = (to - from).Days;

                Result(results, "Everyday_Age", Format("Everyday_YMD", age.Years, age.Months, age.Days));
                Result(results, "Everyday_NextBirthday",
                    Format("Everyday_MD", (until.Years * 12) + until.Months, until.Days, (next - to).Days));
                Result(results, "Everyday_TotalYears", Whole(age.Years));
                Result(results, "Everyday_TotalMonths", Whole((age.Years * 12) + age.Months));
                Result(results, "Everyday_TotalWeeks", Whole(days / 7));
                Result(results, "Everyday_TotalDays", Whole(days));
                Result(results, "Everyday_TotalHours", Whole(days * 24L));
                Result(results, "Everyday_TotalMinutes", Whole(days * 1440L));
            }

            birth.DateChanged += (s, e) => Update();
            asOf.DateChanged += (s, e) => Update();
            Update();
        }

        private void BuildDiscount(ViewMode mode, Panel inputs, Panel results)
        {
            var price = NumberInput(inputs, "Everyday_Price");
            var percent = NumberInput(inputs, "Everyday_DiscountPercent");
            m_firstInputs[mode] = price;

            Bind(results, new[] { price, percent }, v =>
            {
                if (v[1] > 100) return false;
                double savings = v[0] * v[1] / 100;
                Result(results, "Everyday_FinalPrice", Money(v[0] - savings));
                Result(results, "Everyday_Savings", Money(savings));
                return true;
            });
        }

        private void BuildBmi(ViewMode mode, Panel inputs, Panel results)
        {
            var age = NumberInput(inputs, "Everyday_AgeYears");
            var sex = ChoiceInput(inputs, "Everyday_Sex", Text("Everyday_Male"), Text("Everyday_Female"));
            var weight = NumberInput(inputs, "Everyday_WeightKg");
            var height = NumberInput(inputs, "Everyday_HeightCm");
            m_firstInputs[mode] = age;

            var update = Bind(results, new[] { age, weight, height }, v =>
            {
                if (v[0] > 130 || v[1] <= 0 || v[1] > 700 || v[2] < 30 || v[2] > 280) return false;
                double bmi = EverydayMath.Bmi(v[1], v[2]);
                // Classify the value as displayed, so "25.0" is never labelled "Normal".
                double shown = Math.Round(bmi, 1, MidpointRounding.AwayFromZero);
                double square = (v[2] / 100) * (v[2] / 100);

                Result(results, "Everyday_Bmi", shown.ToString("N1", CultureInfo.CurrentCulture));
                Result(results, "Everyday_Category",
                    Text("Everyday_" + EverydayMath.Classify(shown, v[0], sex.SelectedIndex == 1)));
                if (v[0] >= 19)
                {
                    Result(results, "Everyday_HealthyWeight", Format("Everyday_KgRange",
                        (18.5 * square).ToString("N1", CultureInfo.CurrentCulture),
                        (24.9 * square).ToString("N1", CultureInfo.CurrentCulture)));
                }
                else
                {
                    Message(results, "Everyday_ChildNote");
                }
                return true;
            });
            sex.SelectionChanged += (s, e) => update();
        }

        private void BuildLoan(ViewMode mode, Panel inputs, Panel results)
        {
            var amount = NumberInput(inputs, "Everyday_LoanAmount");
            var rate = NumberInput(inputs, "Everyday_AnnualRate");
            var term = NumberInput(inputs, "Everyday_TermMonths");
            m_firstInputs[mode] = amount;

            Bind(results, new[] { amount, rate, term }, v =>
            {
                if (v[0] <= 0 || v[0] > 1e15 || v[1] > 1000 || v[2] < 1 || v[2] > 600 || v[2] != Math.Floor(v[2])) return false;
                int months = (int)v[2];
                double payment = EverydayMath.AnnuityPayment(v[0], v[1], months);
                double diffInterest = EverydayMath.DifferentiatedInterest(v[0], v[1], months);

                Result(results, "Everyday_Annuity", Money(payment));
                Result(results, "Everyday_AnnuityInterest", Money((payment * months) - v[0]));
                Result(results, "Everyday_AnnuityTotal", Money(payment * months));
                Result(results, "Everyday_DiffFirst", Money(EverydayMath.DifferentiatedFirstPayment(v[0], v[1], months)));
                Result(results, "Everyday_DiffLast", Money(EverydayMath.DifferentiatedLastPayment(v[0], v[1], months)));
                Result(results, "Everyday_DiffInterest", Money(diffInterest));
                Result(results, "Everyday_DiffTotal", Money(v[0] + diffInterest));
                return true;
            });
        }

        private void BuildInvestment(ViewMode mode, Panel inputs, Panel results)
        {
            var initial = NumberInput(inputs, "Everyday_Initial");
            var monthly = NumberInput(inputs, "Everyday_Monthly");
            monthly.Text = "0";
            var rate = NumberInput(inputs, "Everyday_AnnualRate");
            var years = NumberInput(inputs, "Everyday_TermYears");
            Message(inputs, "Everyday_InvestNote");
            m_firstInputs[mode] = initial;

            Bind(results, new[] { initial, monthly, rate, years }, v =>
            {
                if (v[0] > 1e15 || v[1] > 1e15 || v[2] > 100 || v[3] <= 0 || v[3] > 100) return false;
                int months = (int)Math.Round(v[3] * 12);
                if (months < 1) return false;
                double total = EverydayMath.FutureValue(v[0], v[1], v[2], months);
                double invested = v[0] + (v[1] * months);

                Result(results, "Everyday_FutureValue", Money(total));
                Result(results, "Everyday_Contributed", Money(invested));
                Result(results, "Everyday_Earnings", Money(total - invested));
                return true;
            });
        }

        private void BuildTax(ViewMode mode, Panel inputs, Panel results)
        {
            var amount = NumberInput(inputs, "Everyday_Amount");
            var rate = NumberInput(inputs, "Everyday_TaxRate");
            var kind = new ComboBox { Header = Text("Everyday_TaxMode"), HorizontalAlignment = HorizontalAlignment.Stretch };
            kind.Items.Add(Text("Everyday_TaxAdd"));
            kind.Items.Add(Text("Everyday_TaxExtract"));
            kind.SelectedIndex = 0;
            inputs.Children.Add(kind);
            m_firstInputs[mode] = amount;

            var update = Bind(results, new[] { amount, rate }, v =>
            {
                if (v[0] > 1e15 || v[1] > 100) return false;
                bool included = kind.SelectedIndex == 1;
                double tax = included ? EverydayMath.TaxFromGross(v[0], v[1]) : EverydayMath.TaxFromNet(v[0], v[1]);
                double net = included ? v[0] - tax : v[0];

                Result(results, "Everyday_Net", Money(net));
                Result(results, "Everyday_Tax", Money(tax));
                Result(results, "Everyday_Gross", Money(net + tax));
                return true;
            });
            kind.SelectionChanged += (s, e) => update();
        }

        private void BuildPercent(ViewMode mode, Panel inputs, Panel results)
        {
            var number = NumberInput(inputs, "Everyday_NumberA");
            var other = NumberInput(inputs, "Everyday_NumberB");
            m_firstInputs[mode] = number;

            Bind(results, new[] { number, other }, v =>
            {
                if (v[0] > 1e15 || v[1] > 1e15) return false;
                double part = v[0] * v[1] / 100;
                Result(results, "Everyday_PercentOf", Money(part));
                Result(results, "Everyday_PercentAdd", Money(v[0] + part));
                Result(results, "Everyday_PercentSubtract", Money(v[0] - part));
                if (v[1] != 0)
                {
                    Result(results, "Everyday_PercentRatio", Money(v[0] / v[1] * 100) + " %");
                }
                return true;
            });
        }

        private void BuildSplit(ViewMode mode, Panel inputs, Panel results)
        {
            var total = NumberInput(inputs, "Everyday_Bill");
            var people = NumberInput(inputs, "Everyday_People");
            var tip = NumberInput(inputs, "Everyday_Tip");
            tip.Text = "0";
            m_firstInputs[mode] = total;

            Bind(results, new[] { total, people, tip }, v =>
            {
                if (v[0] > 1e15 || v[1] < 1 || v[1] > 1000 || v[1] != Math.Floor(v[1]) || v[2] > 100) return false;
                double tips = v[0] * v[2] / 100;
                Result(results, "Everyday_PerPerson", Money((v[0] + tips) / v[1]));
                Result(results, "Everyday_TipAmount", Money(tips));
                Result(results, "Everyday_BillTotal", Money(v[0] + tips));
                return true;
            });
        }

        private void BuildNumeral(ViewMode mode, Panel inputs, Panel results)
        {
            var number = new TextBox { Header = Text("Everyday_Number"), MaxLength = 64 };
            inputs.Children.Add(number);
            var from = ChoiceInput(inputs, "Everyday_FromBase",
                Text("Everyday_Decimal"), Text("Everyday_Binary"), Text("Everyday_Octal"), Text("Everyday_Hex"));
            int[] bases = { 10, 2, 8, 16 };
            m_firstInputs[mode] = number;

            void Update()
            {
                results.Children.Clear();
                if (!EverydayMath.TryParseInBase(number.Text, bases[from.SelectedIndex], out BigInteger value))
                {
                    Message(results, string.IsNullOrWhiteSpace(number.Text) ? "Everyday_EnterValues" : "Everyday_Invalid");
                    return;
                }

                Result(results, "Everyday_Decimal", EverydayMath.ToBase(value, 10));
                Result(results, "Everyday_Binary", EverydayMath.ToBase(value, 2));
                Result(results, "Everyday_Octal", EverydayMath.ToBase(value, 8));
                Result(results, "Everyday_Hex", EverydayMath.ToBase(value, 16));
            }

            number.TextChanged += (s, e) => Update();
            from.SelectionChanged += (s, e) => Update();
            Update();
        }

        private void BuildFuel(ViewMode mode, Panel inputs, Panel results)
        {
            var distance = NumberInput(inputs, "Everyday_Distance");
            var consumption = NumberInput(inputs, "Everyday_Consumption");
            var price = NumberInput(inputs, "Everyday_FuelPrice");
            m_firstInputs[mode] = distance;

            Bind(results, new[] { distance, consumption, price }, v =>
            {
                if (v[0] > 1e9 || v[1] > 1000 || v[2] > 1e9) return false;
                double liters = v[0] * v[1] / 100;
                Result(results, "Everyday_Liters", Money(liters));
                Result(results, "Everyday_TripCost", Money(liters * v[2]));
                Result(results, "Everyday_CostPerKm", Money(v[1] * v[2] / 100));
                return true;
            });
        }

        // Recalculates on every edit. compute returns false when a value is out of range.
        private static Action Bind(Panel results, TextBox[] boxes, Func<double[], bool> compute)
        {
            void Update()
            {
                results.Children.Clear();
                var values = new double[boxes.Length];
                for (int i = 0; i < boxes.Length; i++)
                {
                    if (!EverydayMath.TryParse(boxes[i].Text, out values[i]))
                    {
                        Message(results, string.IsNullOrWhiteSpace(boxes[i].Text) ? "Everyday_EnterValues" : "Everyday_Invalid");
                        return;
                    }
                }

                if (!compute(values))
                {
                    Message(results, "Everyday_Invalid");
                }
            }

            foreach (var box in boxes)
            {
                box.TextChanged += (s, e) => Update();
            }
            Update();
            return Update;
        }

        private static ComboBox ChoiceInput(Panel panel, string key, params string[] items)
        {
            var box = new ComboBox { Header = Text(key), HorizontalAlignment = HorizontalAlignment.Stretch };
            foreach (var item in items)
            {
                box.Items.Add(item);
            }
            box.SelectedIndex = 0;
            panel.Children.Add(box);
            return box;
        }

        private static TextBox NumberInput(Panel panel, string key)
        {
            var scope = new InputScope();
            scope.Names.Add(new InputScopeName(InputScopeNameValue.Number));
            var box = new TextBox { Header = Text(key), InputScope = scope, MaxLength = 24 };
            panel.Children.Add(box);
            return box;
        }

        private static CalendarDatePicker DateInput(Panel panel, string key, DateTimeOffset? date)
        {
            var picker = new CalendarDatePicker
            {
                Header = Text(key),
                // The default range starts only 100 years ago.
                MinDate = new DateTimeOffset(new DateTime(1900, 1, 1)),
                MaxDate = DateTimeOffset.Now.AddYears(100),
                Date = date,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            panel.Children.Add(picker);
            return picker;
        }

        private static void Result(Panel panel, string labelKey, string value) => Result(panel, labelKey, value, Text(labelKey));

        private static void Result(Panel panel, string labelKey, string value, string label)
        {
            var text = new TextBlock { Text = value, FontSize = 20, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            AutomationProperties.SetName(text, label + ": " + value);

            var row = new StackPanel();
            row.Children.Add(new TextBlock { Text = label, Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
            row.Children.Add(text);
            panel.Children.Add(row);
        }

        // Cells laid out like a written fraction. A whole example may have several of them
        // with signs between, and can be switched to a typed line for brackets and powers.
        private static FrameworkElement FractionInput(TextBox line, bool several, Action changed, out Control first)
        {
            const int MaxTerms = 5;
            var terms = new List<TextBox[]>();
            var signs = new List<ComboBox>();
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Padding = new Thickness(0, 0, 0, 8) };
            string header = (string)line.Header;

            // The line is off screen while the cells are used and raises no TextChanged then.
            void Compose()
            {
                line.Text = Joined();
                changed();
            }

            string Joined()
            {
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < terms.Count; i++)
                {
                    string whole = terms[i][0].Text.Trim();
                    string top = terms[i][1].Text.Trim();
                    string bottom = terms[i][2].Text.Trim();
                    bool fraction = top.Length > 0 && bottom.Length > 0;
                    if (!fraction && (whole.Length == 0 || top.Length > 0 || bottom.Length > 0))
                    {
                        return "";
                    }
                    if (i > 0)
                    {
                        text.Append(' ').Append((string)signs[i - 1].SelectedItem).Append(' ');
                    }
                    text.Append(whole);
                    if (fraction)
                    {
                        text.Append(whole.Length > 0 ? " " : "").Append(top).Append('/').Append(bottom);
                    }
                }
                return text.ToString();
            }

            TextBox Cell(string example, double width, string name)
            {
                var cell = new TextBox
                {
                    PlaceholderText = example,
                    MinWidth = width,
                    CornerRadius = new CornerRadius(8),
                    FontSize = 20,
                    MaxLength = 12,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsSpellCheckEnabled = false,
                    IsTextPredictionEnabled = false
                };
                AutomationProperties.SetName(cell, name);
                cell.TextChanged += (s, e) => Compose();
                cell.KeyDown += (s, e) =>
                {
                    bool enter = e.Key == Windows.System.VirtualKey.Enter;
                    bool up = e.Key == Windows.System.VirtualKey.Up;
                    if (!enter && !up && e.Key != Windows.System.VirtualKey.Down)
                    {
                        return;
                    }

                    int term = terms.FindIndex(cells => Array.IndexOf(cells, cell) >= 0);
                    int place = Array.IndexOf(terms[term], cell);
                    e.Handled = true;

                    // Whole part, numerator, denominator, then the numerator of the next fraction.
                    if (up)
                    {
                        if (place == 2) { terms[term][1].Focus(FocusState.Keyboard); }
                    }
                    else if (place < 2 && (enter || place == 1))
                    {
                        terms[term][place + 1].Focus(FocusState.Keyboard);
                    }
                    else if (enter && term + 1 < terms.Count)
                    {
                        terms[term + 1][1].Focus(FocusState.Keyboard);
                    }
                    else if (enter)
                    {
                        FocusManager.TryMoveFocus(FocusNavigationDirection.Next);
                    }
                };
                return cell;
            }

            void AddTerm(string whole, string top, string bottom)
            {
                if (terms.Count > 0)
                {
                    var sign = new ComboBox { VerticalAlignment = VerticalAlignment.Center, MinWidth = 0, FontSize = 20 };
                    foreach (var symbol in new[] { "+", "−", "×", ":" })
                    {
                        sign.Items.Add(symbol);
                    }
                    sign.SelectedIndex = 0;
                    sign.SelectionChanged += (s, e) => Compose();
                    signs.Add(sign);
                    row.Children.Add(sign);
                }

                string name = header + " " + (terms.Count + 1);
                var cells = new[] { Cell(whole, 56, name + " (1)"), Cell(top, 76, name + " (a)"), Cell(bottom, 76, name + " (b)") };
                terms.Add(cells);

                var stack = new StackPanel { Spacing = 6 };
                var rule = new Rectangle { Height = 3, RadiusX = 1.5, RadiusY = 1.5, Margin = new Thickness(-4, 0, -4, 0) };
                rule.SetBinding(Shape.FillProperty, new Binding { Source = cells[1], Path = new PropertyPath("Foreground") });
                stack.Children.Add(cells[1]);
                stack.Children.Add(rule);
                stack.Children.Add(cells[2]);

                var term = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(4, 0, 4, 0) };
                term.Children.Add(cells[0]);
                term.Children.Add(stack);
                row.Children.Add(term);
            }

            if (several)
            {
                AddTerm("1", "2", "3");
                AddTerm("", "5", "6");
            }
            else
            {
                // The example of a single fraction is written "3/4".
                var parts = line.PlaceholderText.Split('/');
                AddTerm("", parts[0], parts[parts.Length - 1]);
            }
            first = terms[0][0];

            var cellsView = new ScrollViewer
            {
                Content = row,
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var editor = new StackPanel { Spacing = 8 };
            editor.Children.Add(new TextBlock { Text = header, TextWrapping = TextWrapping.Wrap });
            editor.Children.Add(cellsView);
            if (!several)
            {
                return editor;
            }

            var add = new Button { Content = "+ a/b" };
            var remove = new Button { Content = "− a/b", IsEnabled = false };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            buttons.Children.Add(add);
            buttons.Children.Add(remove);
            editor.Children.Add(buttons);

            void Count()
            {
                add.IsEnabled = terms.Count < MaxTerms;
                remove.IsEnabled = terms.Count > 2;
                Compose();
            }
            add.Click += (s, e) =>
            {
                AddTerm("", "", "");
                Count();
            };
            remove.Click += (s, e) =>
            {
                terms.RemoveAt(terms.Count - 1);
                signs.RemoveAt(signs.Count - 1);
                // The last term and the sign before it.
                row.Children.RemoveAt(row.Children.Count - 1);
                row.Children.RemoveAt(row.Children.Count - 1);
                Count();
            };

            var host = new Border { Child = editor };
            var mode = new ToggleButton { Content = "( ) xⁿ", HorizontalAlignment = HorizontalAlignment.Right };
            mode.Click += (s, e) =>
            {
                bool typed = mode.IsChecked == true;
                host.Child = typed ? (UIElement)line : editor;
                if (!typed)
                {
                    Compose();
                }
            };

            var both = new StackPanel { Spacing = 8 };
            both.Children.Add(host);
            both.Children.Add(mode);
            return both;
        }

        // Draws every "a/b" with a bar, and each step after "=" on a line of its own.
        private static FrameworkElement Stacked(string value, string name)
        {
            var lines = new StackPanel { Spacing = 8, Margin = new Thickness(0, 4, 0, 4) };
            var steps = value.Split(new[] { " = " }, StringSplitOptions.None);
            var packed = new List<string>();
            for (int i = 0; i < steps.Length; i++)
            {
                string step = (i > 0 ? "= " : "") + steps[i];
                if (i > 0 && packed[packed.Count - 1].Length + step.Length <= 24)
                {
                    packed[packed.Count - 1] += " " + step;
                }
                else
                {
                    packed.Add(step);
                }
            }

            foreach (string text in packed)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal };
                int done = 0;
                foreach (Match match in Regex.Matches(text, @"([-−]?)(\d+)/(\d+)"))
                {
                    Piece(line, text.Substring(done, match.Index - done) + match.Groups[1].Value);
                    line.Children.Add(Bar(match.Groups[2].Value, match.Groups[3].Value));
                    done = match.Index + match.Length;
                }
                Piece(line, text.Substring(done));
                lines.Children.Add(line);
            }

            var scroller = new ScrollViewer
            {
                Content = lines,
                HorizontalScrollMode = ScrollMode.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            AutomationProperties.SetName(scroller, name);
            return scroller;
        }

        private static void Piece(Panel line, string text)
        {
            if (text.Length > 0)
            {
                // XAML trims the outer spaces of a TextBlock, so they are made non-breaking.
                line.Children.Add(new TextBlock
                {
                    Text = text.Replace(' ', '\u00A0'),
                    FontSize = 24,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
        }

        private static FrameworkElement Bar(string top, string bottom)
        {
            var numerator = new TextBlock { Text = top, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center };
            var denominator = new TextBlock { Text = bottom, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center };
            var rule = new Rectangle { Height = 2, MinWidth = 22 };
            rule.SetBinding(Shape.FillProperty, new Binding { Source = numerator, Path = new PropertyPath("Foreground") });

            var fraction = new StackPanel { Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
            fraction.Children.Add(numerator);
            fraction.Children.Add(rule);
            fraction.Children.Add(denominator);
            return fraction;
        }

        private static void Message(Panel panel, string key) =>
            panel.Children.Add(new TextBlock { Text = Text(key), Opacity = 0.7, TextWrapping = TextWrapping.Wrap });

        private static string Text(string key) => AppResourceProvider.GetInstance().GetResourceString(key);

        private static string Format(string key, params object[] args) =>
            string.Format(CultureInfo.CurrentCulture, Text(key), args);

        private static string Money(double value) => value.ToString("N2", CultureInfo.CurrentCulture);

        private static string Whole(long value) => value.ToString("N0", CultureInfo.CurrentCulture);
    }
}

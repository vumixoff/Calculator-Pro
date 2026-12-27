// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.Globalization;

using Windows.Foundation;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

using CalculatorApp.Common;
using CalculatorApp.ViewModel.Common;

namespace CalculatorApp
{
    /// <summary>
    /// Graphing mode of this build. Microsoft's graphing engine is not open source,
    /// so functions of x are parsed and drawn here.
    /// </summary>
    public sealed class GraphPlotter : UserControl
    {
        private static readonly Color[] Palette =
        {
            Color.FromArgb(255, 0, 120, 215), Color.FromArgb(255, 209, 52, 56), Color.FromArgb(255, 16, 137, 62)
        };

        private const double DefaultScale = 40; // pixels per unit

        private readonly Canvas m_canvas = new Canvas { Background = new SolidColorBrush(Colors.Transparent) };
        private readonly TextBox[] m_inputs = new TextBox[3];
        private readonly Func<double, double>[] m_functions = new Func<double, double>[3];
        private readonly TextBlock m_status = new TextBlock { Opacity = 0.8, TextWrapping = TextWrapping.Wrap };

        private readonly TextBlock m_error = new TextBlock
        {
            Foreground = new SolidColorBrush(Palette[1]), TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed
        };

        private double m_centerX;
        private double m_centerY;
        private double m_scale = DefaultScale;
        private Point? m_drag;

        public GraphPlotter()
        {
            var inputs = new StackPanel { Spacing = 6 };
            for (int i = 0; i < m_inputs.Length; i++)
            {
                var box = new TextBox
                {
                    PlaceholderText = i == 0 ? "sin(x)" : (i == 1 ? "x^2 / 4" : "1 / x"),
                    BorderBrush = new SolidColorBrush(Palette[i]),
                    BorderThickness = new Thickness(6, 1, 1, 1),
                    IsSpellCheckEnabled = false,
                    IsTextPredictionEnabled = false
                };
                AutomationProperties.SetAutomationId(box, "GraphInput" + (i + 1));
                AutomationProperties.SetName(box, "y" + (i + 1));
                box.TextChanged += (s, e) => Update();
                m_inputs[i] = box;
                inputs.Children.Add(box);
            }

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            buttons.Children.Add(Button("+", () => Zoom(1.5)));
            buttons.Children.Add(Button("−", () => Zoom(1 / 1.5)));
            buttons.Children.Add(Button(Text("Graph_Reset"), () =>
            {
                m_centerX = m_centerY = 0;
                m_scale = DefaultScale;
                Draw();
            }));

            var top = new StackPanel { Spacing = 8, MaxWidth = 640, Margin = new Thickness(12, 0, 12, 8) };
            // In a narrow window the inputs would cover the mode name, so they start below it.
            SizeChanged += (s, e) => top.Margin = new Thickness(12, e.NewSize.Width < 1100 ? 48 : 0, 12, 8);
            top.Children.Add(inputs);
            top.Children.Add(buttons);
            top.Children.Add(m_error);
            top.Children.Add(m_status);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            Grid.SetRow(m_canvas, 1);
            root.Children.Add(top);
            root.Children.Add(m_canvas);
            Content = root;

            m_canvas.SizeChanged += (s, e) =>
            {
                m_canvas.Clip = new RectangleGeometry { Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
                Draw();
            };
            m_canvas.PointerPressed += OnPointerPressed;
            m_canvas.PointerMoved += OnPointerMoved;
            m_canvas.PointerReleased += (s, e) => { m_drag = null; m_canvas.ReleasePointerCaptures(); };
            m_canvas.PointerCaptureLost += (s, e) => m_drag = null;
            m_canvas.PointerWheelChanged += (s, e) =>
            {
                Zoom(e.GetCurrentPoint(m_canvas).Properties.MouseWheelDelta > 0 ? 1.2 : 1 / 1.2);
                e.Handled = true;
            };

            Update();
        }

        public void SetDefaultFocus() => m_inputs[0].Focus(FocusState.Programmatic);

        private static string Text(string key) => AppResourceProvider.GetInstance().GetResourceString(key);

        private static Button Button(string text, Action action)
        {
            var button = new Button { Content = text, MinWidth = 40 };
            button.Click += (s, e) => action();
            return button;
        }

        private void Zoom(double factor)
        {
            m_scale = Math.Max(0.001, Math.Min(100000, m_scale * factor));
            Draw();
        }

        private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            m_drag = e.GetCurrentPoint(m_canvas).Position;
            m_canvas.CapturePointer(e.Pointer);
        }

        private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            var point = e.GetCurrentPoint(m_canvas).Position;
            if (m_drag is Point from)
            {
                m_centerX -= (point.X - from.X) / m_scale;
                m_centerY += (point.Y - from.Y) / m_scale;
                m_drag = point;
                Draw();
                return;
            }

            // Show the values of the functions under the pointer.
            double x = m_centerX + (point.X - m_canvas.ActualWidth / 2) / m_scale;
            var parts = new List<string> { "x = " + Number(x) };
            for (int i = 0; i < m_functions.Length; i++)
            {
                if (m_functions[i] != null)
                {
                    double y = m_functions[i](x);
                    parts.Add("y" + (i + 1) + " = " + (double.IsNaN(y) || double.IsInfinity(y) ? "—" : Number(y)));
                }
            }
            m_status.Text = string.Join("    ", parts);
        }

        private static string Number(double value) => Math.Round(value, 4).ToString("0.####", CultureInfo.CurrentCulture);

        private void Update()
        {
            string wrong = null;
            for (int i = 0; i < m_inputs.Length; i++)
            {
                m_functions[i] = MathExpression.Parse(m_inputs[i].Text);
                if (m_functions[i] == null && m_inputs[i].Text.Trim().Length > 0)
                {
                    wrong = Text("Graph_Error") + " y" + (i + 1);
                }
            }
            m_error.Text = wrong ?? "";
            m_error.Visibility = wrong == null ? Visibility.Collapsed : Visibility.Visible;
            m_status.Text = Text("Graph_Hint");
            Draw();
        }

        // A round distance between grid lines: 1, 2 or 5 times a power of ten.
        private double GridStep()
        {
            double raw = 70 / m_scale;
            double power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            double rest = raw / power;
            return power * (rest < 2 ? 2 : (rest < 5 ? 5 : 10));
        }

        private void Draw()
        {
            double width = m_canvas.ActualWidth;
            double height = m_canvas.ActualHeight;
            m_canvas.Children.Clear();
            if (width < 1 || height < 1)
            {
                return;
            }

            var grid = new SolidColorBrush(Color.FromArgb(50, 128, 128, 128));
            var axis = new SolidColorBrush(Color.FromArgb(220, 128, 128, 128));
            double left = m_centerX - width / 2 / m_scale;
            double bottom = m_centerY - height / 2 / m_scale;
            double step = GridStep();
            double axisX = Math.Max(0, Math.Min(width - 1, (0 - left) * m_scale));
            double axisY = Math.Max(0, Math.Min(height - 1, height - (0 - bottom) * m_scale));

            for (double i = Math.Ceiling(left / step); i * step <= left + width / m_scale; i++)
            {
                double px = (i * step - left) * m_scale;
                AddLine(px, 0, px, height, i == 0 ? axis : grid);
                if (i != 0)
                {
                    AddLabel(i * step, px + 3, Math.Min(height - 18, axisY + 2));
                }
            }
            for (double i = Math.Ceiling(bottom / step); i * step <= bottom + height / m_scale; i++)
            {
                double py = height - (i * step - bottom) * m_scale;
                AddLine(0, py, width, py, i == 0 ? axis : grid);
                if (i != 0)
                {
                    AddLabel(i * step, Math.Min(width - 40, axisX + 4), py - 16);
                }
            }

            for (int f = 0; f < m_functions.Length; f++)
            {
                var function = m_functions[f];
                if (function == null)
                {
                    continue;
                }

                var brush = new SolidColorBrush(Palette[f]);
                var points = new PointCollection();
                double previous = double.NaN;
                for (double px = 0; px <= width; px++)
                {
                    double py = height - (function(left + px / m_scale) - bottom) * m_scale;
                    bool valid = !double.IsNaN(py) && !double.IsInfinity(py);
                    // A jump taller than the view is a break such as 1/x at zero, not a slope.
                    if (!valid || Math.Abs(py - previous) > height)
                    {
                        AddCurve(points, brush);
                        points = new PointCollection();
                    }
                    if (valid)
                    {
                        points.Add(new Point(px, Math.Max(-height, Math.Min(2 * height, py))));
                    }
                    previous = valid ? py : double.NaN;
                }
                AddCurve(points, brush);
            }
        }

        private void AddCurve(PointCollection points, Brush brush)
        {
            if (points.Count > 1)
            {
                m_canvas.Children.Add(new Polyline { Points = points, Stroke = brush, StrokeThickness = 2 });
            }
        }

        private void AddLine(double x1, double y1, double x2, double y2, Brush brush)
        {
            m_canvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = brush, StrokeThickness = 1 });
        }

        private void AddLabel(double value, double x, double y)
        {
            var label = new TextBlock { Text = value.ToString("G6", CultureInfo.CurrentCulture), FontSize = 11, Opacity = 0.7 };
            Canvas.SetLeft(label, x);
            Canvas.SetTop(label, y);
            m_canvas.Children.Add(label);
        }
    }
}

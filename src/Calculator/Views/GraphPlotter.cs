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

        // The elements are kept and only their shapes replaced: creating them anew on every
        // pointer move made dragging stutter.
        private readonly Path m_gridLines = Stroke(Color.FromArgb(50, 128, 128, 128), 1);
        private readonly Path m_axisLines = Stroke(Color.FromArgb(220, 128, 128, 128), 1);
        private readonly Path[] m_curves = { Stroke(Palette[0], 2), Stroke(Palette[1], 2), Stroke(Palette[2], 2) };
        private readonly List<TextBlock> m_labels = new List<TextBlock>();
        private int m_labelCount;
        private bool m_drawPending;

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

            m_canvas.Children.Add(m_gridLines);
            m_canvas.Children.Add(m_axisLines);
            foreach (var curve in m_curves)
            {
                m_canvas.Children.Add(curve);
            }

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
                var point = e.GetCurrentPoint(m_canvas);
                // The wheel zooms around the point under the mouse.
                Zoom(point.Properties.MouseWheelDelta > 0 ? 1.2 : 1 / 1.2, point.Position);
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

        private void Zoom(double factor) => Zoom(factor, new Point(m_canvas.ActualWidth / 2, m_canvas.ActualHeight / 2));

        private void Zoom(double factor, Point around)
        {
            double scale = Math.Max(0.001, Math.Min(100000, m_scale * factor));
            double dx = around.X - (m_canvas.ActualWidth / 2);
            double dy = around.Y - (m_canvas.ActualHeight / 2);
            m_centerX += (dx / m_scale) - (dx / scale);
            m_centerY -= (dy / m_scale) - (dy / scale);
            m_scale = scale;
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

        // Several pointer events arrive between two frames; only one drawing per frame is needed.
        private void Draw()
        {
            if (!m_drawPending)
            {
                m_drawPending = true;
                CompositionTarget.Rendering += OnRendering;
            }
        }

        private void OnRendering(object sender, object args)
        {
            CompositionTarget.Rendering -= OnRendering;
            m_drawPending = false;
            Render();
        }

        private void Render()
        {
            double width = m_canvas.ActualWidth;
            double height = m_canvas.ActualHeight;
            if (width < 1 || height < 1)
            {
                return;
            }

            var grid = new PathGeometry();
            var axes = new PathGeometry();
            m_labelCount = 0;
            double left = m_centerX - width / 2 / m_scale;
            double bottom = m_centerY - height / 2 / m_scale;
            double step = GridStep();
            double axisX = Math.Max(0, Math.Min(width - 1, (0 - left) * m_scale));
            double axisY = Math.Max(0, Math.Min(height - 1, height - (0 - bottom) * m_scale));

            for (double i = Math.Ceiling(left / step); i * step <= left + width / m_scale; i++)
            {
                double px = (i * step - left) * m_scale;
                AddLine(i == 0 ? axes : grid, px, 0, px, height);
                if (i != 0)
                {
                    AddLabel(i * step, px + 3, Math.Min(height - 18, axisY + 2));
                }
            }
            for (double i = Math.Ceiling(bottom / step); i * step <= bottom + height / m_scale; i++)
            {
                double py = height - (i * step - bottom) * m_scale;
                AddLine(i == 0 ? axes : grid, 0, py, width, py);
                if (i != 0)
                {
                    AddLabel(i * step, Math.Min(width - 40, axisX + 4), py - 16);
                }
            }
            m_gridLines.Data = grid;
            m_axisLines.Data = axes;
            for (int i = m_labelCount; i < m_labels.Count; i++)
            {
                m_labels[i].Visibility = Visibility.Collapsed;
            }

            for (int f = 0; f < m_functions.Length; f++)
            {
                var function = m_functions[f];
                var curve = new PathGeometry();
                if (function != null)
                {
                    var points = new List<Point>();
                    double previous = double.NaN;
                    double At(double px) => height - (function(left + px / m_scale) - bottom) * m_scale;
                    Point Clamped(double px, double py) => new Point(px, Math.Max(-height, Math.Min(2 * height, py)));
                    for (double px = 0; px <= width; px++)
                    {
                        double py = At(px);
                        bool valid = IsFinite(py);
                        bool wasValid = IsFinite(previous);
                        // The domain can end between two pixels, as sqrt(4 - x^2) does: draw up to that edge.
                        if (wasValid && !valid)
                        {
                            double edge = DomainEdge(At, px - 1, px);
                            if (edge - (px - 1) > 0.001 && Math.Abs(At(edge) - previous) <= height)
                            {
                                points.Add(Clamped(edge, At(edge)));
                            }
                        }
                        // A jump taller than the view is a break such as 1/x at zero, not a slope.
                        if (!valid || Math.Abs(py - previous) > height)
                        {
                            AddFigure(curve, points);
                            points.Clear();
                        }
                        if (valid)
                        {
                            if (!wasValid && px > 0)
                            {
                                double edge = DomainEdge(At, px, px - 1);
                                if (px - edge > 0.001 && Math.Abs(At(edge) - py) <= height)
                                {
                                    points.Add(Clamped(edge, At(edge)));
                                }
                            }
                            AddPoint(points, Clamped(px, py));
                        }
                        previous = valid ? py : double.NaN;
                    }
                    AddFigure(curve, points);
                }
                m_curves[f].Data = curve;
            }
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        // Bisects between a point inside the domain and one outside it.
        private static double DomainEdge(Func<double, double> function, double inside, double outside)
        {
            for (int i = 0; i < 30; i++)
            {
                double middle = (inside + outside) / 2;
                if (IsFinite(function(middle)))
                {
                    inside = middle;
                }
                else
                {
                    outside = middle;
                }
            }
            return inside;
        }

        // Points on a straight stretch are merged, which keeps flat curves cheap to draw.
        private static void AddPoint(List<Point> points, Point next)
        {
            int count = points.Count;
            if (count > 1)
            {
                var first = points[count - 2];
                var middle = points[count - 1];
                double expected = first.Y + (next.Y - first.Y) * (middle.X - first.X) / (next.X - first.X);
                if (Math.Abs(middle.Y - expected) < 0.1 && next.X - first.X <= 8)
                {
                    points[count - 1] = next;
                    return;
                }
            }
            points.Add(next);
        }

        private static void AddFigure(PathGeometry geometry, List<Point> points)
        {
            if (points.Count < 2)
            {
                return;
            }

            var segment = new PolyLineSegment();
            for (int i = 1; i < points.Count; i++)
            {
                segment.Points.Add(points[i]);
            }
            var figure = new PathFigure { StartPoint = points[0], IsClosed = false, IsFilled = false };
            figure.Segments.Add(segment);
            geometry.Figures.Add(figure);
        }

        private static void AddLine(PathGeometry geometry, double x1, double y1, double x2, double y2)
        {
            var figure = new PathFigure { StartPoint = new Point(x1, y1), IsClosed = false, IsFilled = false };
            figure.Segments.Add(new LineSegment { Point = new Point(x2, y2) });
            geometry.Figures.Add(figure);
        }

        private static Path Stroke(Color color, double thickness) =>
            new Path { Stroke = new SolidColorBrush(color), StrokeThickness = thickness };

        private void AddLabel(double value, double x, double y)
        {
            if (m_labelCount == m_labels.Count)
            {
                var created = new TextBlock { FontSize = 11, Opacity = 0.7 };
                m_labels.Add(created);
                m_canvas.Children.Add(created);
            }

            var label = m_labels[m_labelCount++];
            label.Text = value.ToString("G6", CultureInfo.CurrentCulture);
            label.Visibility = Visibility.Visible;
            Canvas.SetLeft(label, x);
            Canvas.SetTop(label, y);
        }
    }
}

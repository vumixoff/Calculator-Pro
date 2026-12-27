// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;

using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

using CalculatorApp.ViewModel.Common;

namespace CalculatorApp
{
    /// <summary>
    /// Journal of the converter and the everyday calculators. The standard and scientific
    /// modes keep their own history. Like that history, it lasts until the app is closed.
    /// </summary>
    public static class Journal
    {
        public sealed class Entry
        {
            public string Title { get; set; }
            public string Input { get; set; }
            public string Result { get; set; }
            // Entries with the same key, made shortly after each other, are one calculation being typed.
            public string Key { get; set; }
            public DateTime Time { get; set; }
        }

        private const int Capacity = 100;
        private static readonly List<Entry> s_entries = new List<Entry>();
        private static readonly DispatcherTimer s_timer = CreateTimer();
        private static Entry s_pending;

        public static IReadOnlyList<Entry> Entries => s_entries;

        public static event Action Changed;

        // Values change on every key press, so an entry is stored once typing pauses.
        public static void Propose(string title, string key, string input, string result)
        {
            if (s_pending != null && s_pending.Key != key)
            {
                Commit();
            }

            s_pending = new Entry { Title = title, Key = key, Input = input, Result = result };
            s_timer.Stop();
            s_timer.Start();
        }

        public static void Commit()
        {
            s_timer.Stop();
            if (s_pending == null)
            {
                return;
            }

            var entry = s_pending;
            s_pending = null;
            entry.Time = DateTime.Now;

            if (s_entries.Count > 0 && s_entries[0].Key == entry.Key
                && (entry.Time - s_entries[0].Time < TimeSpan.FromSeconds(15)
                    || (s_entries[0].Input == entry.Input && s_entries[0].Result == entry.Result)))
            {
                s_entries[0] = entry;
            }
            else
            {
                s_entries.Insert(0, entry);
                if (s_entries.Count > Capacity)
                {
                    s_entries.RemoveAt(Capacity);
                }
            }
            Changed?.Invoke();
        }

        public static void Clear()
        {
            s_timer.Stop();
            s_pending = null;
            s_entries.Clear();
            Changed?.Invoke();
        }

        private static DispatcherTimer CreateTimer()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            timer.Tick += (s, e) => Commit();
            return timer;
        }
    }

    public sealed class JournalView : UserControl
    {
        private readonly StackPanel m_list = new StackPanel { Spacing = 16 };

        public JournalView()
        {
            var resources = AppResourceProvider.GetInstance();
            var header = new TextBlock
            {
                Text = resources.GetResourceString("Journal_Title"),
                FontSize = 18,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 12)
            };
            var clear = new Button
            {
                Content = resources.GetResourceString("Journal_Clear"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            clear.Click += (s, e) => Journal.Clear();

            var root = new Grid { Padding = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var scroller = new ScrollViewer { Content = m_list };
            Grid.SetRow(scroller, 1);
            Grid.SetRow(clear, 2);
            root.Children.Add(header);
            root.Children.Add(scroller);
            root.Children.Add(clear);
            Content = root;

            Journal.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            m_list.Children.Clear();
            if (Journal.Entries.Count == 0)
            {
                m_list.Children.Add(Line(AppResourceProvider.GetInstance().GetResourceString("Journal_Empty"), 14, 0.7));
                return;
            }

            foreach (var entry in Journal.Entries)
            {
                var item = new StackPanel { Spacing = 2 };
                item.Children.Add(Line(entry.Title + "  " + entry.Time.ToString("t"), 12, 0.6));
                item.Children.Add(Line(entry.Input, 14, 0.8));
                item.Children.Add(Line(entry.Result, 16, 1));
                m_list.Children.Add(item);
            }
        }

        private static TextBlock Line(string text, double size, double opacity) => new TextBlock
        {
            Text = text,
            FontSize = size,
            Opacity = opacity,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true
        };
    }
}

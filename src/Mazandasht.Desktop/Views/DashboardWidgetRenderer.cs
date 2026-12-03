using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Mazandasht.Desktop.Services;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Views
{
    /// <summary>Native WPF, read-only visualizations backed only by local operational queries.</summary>
    public static class DashboardWidgetRenderer
    {
        private static readonly string[] Palette = { "#2EA879", "#E6A34A", "#7EA7D8", "#B58BD6", "#D47B7B", "#78B7C2" };

        public static FrameworkElement BuildLineChart()
        {
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.Last7Days, DateTime.Today, null, null, null);
            return BuildLineChart(range);
        }

        public static FrameworkElement BuildLineChart(DashboardDateRange range)
        {
            if (range == null) throw new ArgumentNullException(nameof(range));
            var rows = DashboardQueryService.GetWeighSummary(range);
            var root = CreatePanel("روند خطی وزن خالص • " + range.DisplayLabel,
                "منبع: قبض‌های باسکول ثبت‌شده در SQLite؛ شامل وضعیت REVIEW؛ گروه‌بندی: " + range.SuggestedGrouping);
            var plot = new Canvas { Width = 1000, Height = 300, ClipToBounds = true, Margin = new Thickness(8, 8, 8, 0) };
            DrawAxes(plot, 1000, 300);
            decimal max = rows.Count == 0 ? 0m : rows.Max(x => x.NetKg);
            if (max <= 0m)
                AddEmpty(plot, "در بازه انتخابی داده وزنی وجود ندارد.");
            else
            {
                var line = new Polyline { Stroke = Brush("#56C69A"), StrokeThickness = 4, StrokeLineJoin = PenLineJoin.Round };
                for (int i = 0; i < rows.Count; i++)
                {
                    double x = 56 + i * (888.0 / Math.Max(1, rows.Count - 1));
                    double y = 238 - (double)(rows[i].NetKg / max) * 190.0;
                    line.Points.Add(new Point(x, y));
                    var marker = new Ellipse { Width = 11, Height = 11, Fill = Brush("#EAF0F2"), Stroke = Brush("#238B65"), StrokeThickness = 3 };
                    Canvas.SetLeft(marker, x - 5.5); Canvas.SetTop(marker, y - 5.5); plot.Children.Add(marker);
                    var value = new TextBlock { Text = rows[i].NetKg.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")), FontSize = 11, Foreground = Brush("#B9D98B") };
                    Canvas.SetLeft(value, x - 34); Canvas.SetTop(value, Math.Max(4, y - 28)); plot.Children.Add(value);
                    var day = new TextBlock { Text = DashboardDateRangeResolver.FormatPersianDate(rows[i].LocalDate), FontSize = 9, Foreground = Brush("#A7B5BE") };
                    Canvas.SetLeft(day, x - 22); Canvas.SetTop(day, 258); plot.Children.Add(day);
                }
                plot.Children.Add(line);
                Panel.SetZIndex(line, 2);
            }
            AddPanelContent(root, plot);
            return root;
        }

        public static FrameworkElement BuildColumnChart()
        {
            var range = DashboardDateRangeResolver.Resolve(DashboardDateRangeResolver.Last7Days, DateTime.Today, null, null, null);
            return BuildColumnChart(range);
        }

        public static FrameworkElement BuildColumnChart(DashboardDateRange range)
        {
            if (range == null) throw new ArgumentNullException(nameof(range));
            var rows = DashboardQueryService.GetWeighSummary(range);
            var root = CreatePanel("نمودار ستونی وزن خالص • " + range.DisplayLabel,
                "مبنای محاسبه: جمع وزن خالص قبض‌های ثبت‌شده؛ نه موجودی قطعی انبار؛ گروه‌بندی: " + range.SuggestedGrouping);
            var plot = new UniformGrid { Columns = Math.Max(1, rows.Count), Margin = new Thickness(8, 12, 8, 4), VerticalAlignment = VerticalAlignment.Stretch };
            decimal max = rows.Count == 0 ? 0m : rows.Max(x => x.NetKg);
            foreach (var row in rows)
            {
                var col = new Grid { Margin = new Thickness(7, 0, 7, 0) };
                col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                col.Children.Add(new TextBlock { Text = row.NetKg.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")), FontSize = 11, Foreground = Brush("#B9D98B"), HorizontalAlignment = HorizontalAlignment.Center });
                var barArea = new Grid { Height = 220, VerticalAlignment = VerticalAlignment.Bottom };
                if (max > 0m && row.NetKg > 0m)
                {
                    double barHeight = Math.Max(4, (double)(row.NetKg / max) * 196);
                    barArea.Children.Add(new Border { Width = 38, Height = barHeight, Background = Brush("#238B65"), CornerRadius = new CornerRadius(7, 7, 2, 2), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center });
                }
                else barArea.Children.Add(new Border { Height = 1, Background = Brush("#34434E"), VerticalAlignment = VerticalAlignment.Bottom });
                Grid.SetRow(barArea, 1); col.Children.Add(barArea);
                var day = new TextBlock { Text = DashboardDateRangeResolver.FormatPersianDate(row.LocalDate), FontSize = 9, Foreground = Brush("#A7B5BE"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 0) };
                Grid.SetRow(day, 2); col.Children.Add(day);
                plot.Children.Add(col);
            }
            if (max <= 0m) plot.Children.Add(new TextBlock { Text = "داده‌ای برای نمایش وجود ندارد.", Foreground = Brush("#A7B5BE"), HorizontalAlignment = HorizontalAlignment.Center });
            AddPanelContent(root, plot);
            return root;
        }

        public static FrameworkElement BuildDocumentStatusDonut()
        {
            var rows = DashboardQueryService.GetDocumentStatusSummary().Where(x => x.Count > 0).ToList();
            int total = rows.Sum(x => x.Count);
            var root = CreatePanel("ترکیب وضعیت اسناد",
                "توزیع تعداد اسناد محلی بر اساس وضعیت؛ بدون نمایش اطلاعات اشخاص");
            var grid = new Grid { Margin = new Thickness(8, 10, 8, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var canvas = new Canvas { Width = 260, Height = 260 };
            if (total == 0)
                AddEmpty(canvas, "هنوز سندی ثبت نشده است.");
            else
            {
                double start = -90;
                double center = 130, outer = 104, inner = 62;
                for (int i = 0; i < rows.Count; i++)
                {
                    double sweep = rows[i].Count * 360.0 / total;
                    if (sweep >= 359.99)
                    {
                        canvas.Children.Add(new Ellipse { Width = outer * 2, Height = outer * 2, Fill = Brush(Palette[i % Palette.Length]), Margin = new Thickness(center - outer, center - outer, 0, 0) });
                        canvas.Children.Add(new Ellipse { Width = inner * 2, Height = inner * 2, Fill = Brush("#111A22"), Margin = new Thickness(center - inner, center - inner, 0, 0) });
                    }
                    else
                    {
                        var path = new Path { Fill = Brush(Palette[i % Palette.Length]), Data = CreateDonutSegment(center, center, outer, inner, start, sweep) };
                        canvas.Children.Add(path);
                    }
                    start += sweep;
                }
                var centerText = new StackPanel { Width = 100, Height = 62, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                centerText.Children.Add(new TextBlock { Text = total.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")), FontSize = 25, FontWeight = FontWeights.Bold, Foreground = Brush("#EAF0F2"), HorizontalAlignment = HorizontalAlignment.Center });
                centerText.Children.Add(new TextBlock { Text = "سند", FontSize = 10, Foreground = Brush("#91A1AB"), HorizontalAlignment = HorizontalAlignment.Center });
                Canvas.SetLeft(centerText, 80); Canvas.SetTop(centerText, 99); canvas.Children.Add(centerText);
            }
            Grid.SetColumn(canvas, 0); grid.Children.Add(canvas);
            var legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            if (total == 0) legend.Children.Add(new TextBlock { Text = "داده‌ای برای تفکیک وضعیت وجود ندارد.", Foreground = Brush("#A7B5BE"), TextWrapping = TextWrapping.Wrap });
            for (int i = 0; i < rows.Count; i++)
            {
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 6) };
                line.Children.Add(new Border { Width = 10, Height = 10, Background = Brush(Palette[i % Palette.Length]), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 8, 0) });
                line.Children.Add(new TextBlock { Text = rows[i].Status + "  " + rows[i].Count.ToString("N0", CultureInfo.GetCultureInfo("fa-IR")), Foreground = Brush("#D8E1E5"), FontSize = 12 });
                legend.Children.Add(line);
            }
            Grid.SetColumn(legend, 1); grid.Children.Add(legend);
            AddPanelContent(root, grid);
            return root;
        }

        public static FrameworkElement BuildRecentWeighTicketsTable()
        {
            var root = CreatePanel("جدول تحلیلی قبض‌های اخیر",
                "اطلاعات اشخاص؛ فقط برای Layout با پروفایل MANAGEMENT");
            var rows = WeighbridgeService.GetRecentTickets(12);
            var grid = new DataGrid
            {
                ItemsSource = rows,
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                CanUserReorderColumns = true,
                CanUserResizeColumns = true,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowHeight = 30,
                FontSize = 11,
                Background = Brush("#111A22"),
                Foreground = Brush("#EAF0F2"),
                BorderBrush = Brush("#34434E"),
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            AddColumn(grid, "شماره قبض", "DocumentNo", 145);
            AddColumn(grid, "تاریخ", "DocumentDate", 130);
            AddColumn(grid, "طرف حساب", "PartyName", 170);
            AddColumn(grid, "محصول", "ProductName", 130);
            AddColumn(grid, "ناخالص kg", "GrossKg", 110, "N2");
            AddColumn(grid, "تار kg", "TareKg", 100, "N2");
            AddColumn(grid, "خالص kg", "NetKg", 110, "N2");
            AddColumn(grid, "وضعیت", "Status", 95);
            AddPanelContent(root, grid);
            return root;
        }

        private static Border CreatePanel(string title, string subtitle)
        {
            var header = new StackPanel();
            header.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brush("#EAF0F2") });
            header.Children.Add(new TextBlock { Text = subtitle, FontSize = 10, Foreground = Brush("#91A1AB"), Margin = new Thickness(0, 5, 0, 0) });
            var contentHost = new ContentControl();
            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(header, 0);
            Grid.SetRow(contentHost, 1);
            content.Children.Add(header);
            content.Children.Add(contentHost);
            return new Border
            {
                Background = Brush("#CC111A22"),
                BorderBrush = Brush("#664D606D"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(16),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 2, Opacity = 0.16 },
                Child = content,
                Tag = contentHost
            };
        }

        private static void AddPanelContent(Border panel, UIElement element)
        {
            var host = panel == null ? null : panel.Tag as ContentControl;
            if (host == null) throw new InvalidOperationException("Widget panel content host is unavailable.");
            host.Content = element;
            panel.Tag = null;
        }

        private static PathGeometry CreateDonutSegment(double cx, double cy, double outer, double inner, double start, double sweep)
        {
            Point outerStart = PointAt(cx, cy, outer, start);
            Point outerEnd = PointAt(cx, cy, outer, start + sweep);
            Point innerEnd = PointAt(cx, cy, inner, start + sweep);
            Point innerStart = PointAt(cx, cy, inner, start);
            var figure = new PathFigure { StartPoint = outerStart, IsClosed = true, IsFilled = true };
            figure.Segments.Add(new ArcSegment(outerEnd, new Size(outer, outer), 0, sweep > 180, SweepDirection.Clockwise, true));
            figure.Segments.Add(new LineSegment(innerEnd, true));
            figure.Segments.Add(new ArcSegment(innerStart, new Size(inner, inner), 0, sweep > 180, SweepDirection.Counterclockwise, true));
            var geometry = new PathGeometry(); geometry.Figures.Add(figure);
            return geometry;
        }

        private static Point PointAt(double cx, double cy, double radius, double degrees)
        {
            double radians = degrees * Math.PI / 180.0;
            return new Point(cx + radius * Math.Cos(radians), cy + radius * Math.Sin(radians));
        }

        private static void DrawAxes(Canvas canvas, double width, double height)
        {
            for (int i = 0; i < 4; i++)
            {
                double y = 48 + i * 62;
                canvas.Children.Add(new Line { X1 = 44, X2 = width - 18, Y1 = y, Y2 = y, Stroke = Brush("#34434E"), StrokeThickness = 1 });
            }
        }

        private static void AddEmpty(Canvas canvas, string message)
        {
            var text = new TextBlock { Text = message, Foreground = Brush("#A7B5BE"), FontSize = 13, Width = 420, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
            Canvas.SetLeft(text, 20); Canvas.SetTop(text, 120); canvas.Children.Add(text);
        }

        private static void AddColumn(DataGrid grid, string header, string binding, double width, string format = null)
        {
            var column = new DataGridTextColumn { Header = header, Width = width };
            column.Binding = new Binding(binding) { StringFormat = format };
            grid.Columns.Add(column);
        }

        private static SolidColorBrush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
    }
}
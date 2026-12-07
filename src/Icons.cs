using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DynamicIsland
{
    public static class Icons
    {
        public static Path MakeStrokeIcon(string pathData, Color color, double size = 16, double strokeWidth = 1.8)
        {
            return new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(color),
                StrokeThickness = strokeWidth,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Fill = Brushes.Transparent,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        public static Path MakeFillIcon(string pathData, Color color, double size = 16)
        {
            return new Path
            {
                Data = Geometry.Parse(pathData),
                Fill = new SolidColorBrush(color),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        // Navigation Icons (24x24 viewBox style)
        public const string Home = "M3 10.5L12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1v-9.5z";
        public const string Music = "M9 18V6l11-2v12 M9 18a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0z M20 16a2.5 2.5 0 1 1-5 0 2.5 2.5 0 0 1 5 0z";
        public const string Timer = "M12 7v5l3 2 M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18z M10 1h4";
        public const string ScreenTime = "M3 4h18v12H3z M8 20h8 M12 16v4";
        public const string System = "M3 12h4l3-7 4 14 3-7h4";
        public const string Clip = "M9 4h6v2H9z M7 5H5a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1V6a1 1 0 0 0-1-1h-2";
        public const string Bell = "M18 8a6 6 0 0 0-12 0c0 7-3 9-3 9h18s-3-2-3-9 M13.73 21a2 2 0 0 1-3.46 0";
        public const string Reminder = "M9 5H7a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2 M9 5a2 2 0 0 0 2 2h2a2 2 0 0 0 2-2 M9 5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2 M9 12h6 M9 16h4";
        public const string Audio = "M11 5L6 9H2v6h4l5 4V5z M15.5 8.5a5 5 0 0 1 0 7 M18.5 6a8.5 8.5 0 0 1 0 12";
        public const string Settings = "M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 1 1-2.83 2.83l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 1 1-4 0v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 1 1-2.83-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 1 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 1 1 2.83-2.83l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 1 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 1 1 2.83 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 1 1 0 4h-.09a1.65 1.65 0 0 0-1.51 1z";
        public const string Close = "M6 6l12 12 M18 6L6 18";
        public const string Bolt = "M13 2L4 14h7l-1 8 9-12h-7l1-8z";
        public const string Sparkles = "M12 3l1.8 4.2L18 9l-4.2 1.8L12 15l-1.8-4.2L6 9l4.2-1.8L12 3z M19 15l1 2.2 2.2 1-2.2 1L19 21.5l-1-2.3-2.2-1 2.2-1L19 15z";
        public const string Heart = "M12 20.5s-7-4.5-9-8.5C1.5 9 3.5 5.5 7 5.5c2 0 3.7 1.1 5 2.8 1.3-1.7 3-2.8 5-2.8 3.5 0 5.5 3.5 4 6.5-2 4-9 8.5-9 8.5z";

        // Media Playback Filled Icons
        public const string Prev = "M6 5h2v14H6V5zm3.5 7l9.5 6V6l-9.5 6z";
        public const string Next = "M16 5h2v14h-2V5zM5 6v12l9.5-6L5 6z";
        public const string Play = "M6 4l14 8-14 8V4z";
        public const string Pause = "M6 4h4v16H6V4zm8 0h4v16h-4V4z";
    }
}

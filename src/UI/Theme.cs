using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CatPawLock.UI
{
    internal static class Theme
    {
        public static readonly FontFamily MainFont = new FontFamily("Microsoft YaHei UI, Segoe UI, PingFang SC, sans-serif");

        public static readonly Color WindowBgColor = Color.FromRgb(0xFA, 0xF6, 0xF0);
        public static readonly Color CardBgColor = Color.FromRgb(0xFF, 0xFF, 0xFF);
        public static readonly Color SubtleFillColor = Color.FromRgb(0xF6, 0xF0, 0xE7);
        public static readonly Color BorderColor = Color.FromRgb(0xEA, 0xE2, 0xD6);
        public static readonly Color DividerColor = Color.FromRgb(0xF1, 0xEA, 0xDF);

        public static readonly Color TextPrimaryColor = Color.FromRgb(0x2D, 0x26, 0x22);
        public static readonly Color TextSecondaryColor = Color.FromRgb(0x7D, 0x72, 0x68);
        public static readonly Color TextMutedColor = Color.FromRgb(0x9E, 0x92, 0x86);

        public static readonly Color AccentColor = Color.FromRgb(0xD9, 0x77, 0x57);
        public static readonly Color AccentHoverColor = Color.FromRgb(0xC9, 0x65, 0x45);
        public static readonly Color AccentPressedColor = Color.FromRgb(0xB5, 0x54, 0x36);
        public static readonly Color AccentSoftColor = Color.FromRgb(0xFD, 0xF1, 0xEB);
        public static readonly Color AccentBorderColor = Color.FromRgb(0xF2, 0xD2, 0xC4);

        public static readonly Color ActiveGreenColor = Color.FromRgb(0x55, 0x82, 0x6B);
        public static readonly Color ActiveGreenHoverColor = Color.FromRgb(0x47, 0x70, 0x5B);
        public static readonly Color ActiveGreenSoftColor = Color.FromRgb(0xED, 0xF5, 0xF0);
        public static readonly Color ActiveGreenBorderColor = Color.FromRgb(0xCF, 0xE3, 0xD7);

        public static readonly Color LockedOrangeColor = Color.FromRgb(0xC8, 0x5E, 0x3D);
        public static readonly Color LockedOrangeSoftColor = Color.FromRgb(0xFC, 0xEE, 0xE8);
        public static readonly Color LockedOrangeBorderColor = Color.FromRgb(0xF0, 0xCD, 0xBE);

        public static readonly Color PausedTaupeColor = Color.FromRgb(0x88, 0x7C, 0x70);
        public static readonly Color PausedTaupeSoftColor = Color.FromRgb(0xF3, 0xED, 0xE5);
        public static readonly Color PausedTaupeBorderColor = Color.FromRgb(0xE2, 0xD8, 0xCB);

        public static readonly Color ToggleOffColor = Color.FromRgb(0xDD, 0xD4, 0xC8);
        public static readonly Color ShadowColor = Color.FromRgb(0x3B, 0x2C, 0x1F);

        public static readonly SolidColorBrush WindowBg = Freeze(new SolidColorBrush(WindowBgColor));
        public static readonly SolidColorBrush CardBg = Freeze(new SolidColorBrush(CardBgColor));
        public static readonly SolidColorBrush SubtleFill = Freeze(new SolidColorBrush(SubtleFillColor));
        public static readonly SolidColorBrush BorderBrush = Freeze(new SolidColorBrush(BorderColor));
        public static readonly SolidColorBrush DividerBrush = Freeze(new SolidColorBrush(DividerColor));

        public static readonly SolidColorBrush TextPrimary = Freeze(new SolidColorBrush(TextPrimaryColor));
        public static readonly SolidColorBrush TextSecondary = Freeze(new SolidColorBrush(TextSecondaryColor));
        public static readonly SolidColorBrush TextMuted = Freeze(new SolidColorBrush(TextMutedColor));

        public static readonly SolidColorBrush Accent = Freeze(new SolidColorBrush(AccentColor));
        public static readonly SolidColorBrush AccentHover = Freeze(new SolidColorBrush(AccentHoverColor));
        public static readonly SolidColorBrush AccentPressed = Freeze(new SolidColorBrush(AccentPressedColor));
        public static readonly SolidColorBrush AccentSoft = Freeze(new SolidColorBrush(AccentSoftColor));
        public static readonly SolidColorBrush AccentBorder = Freeze(new SolidColorBrush(AccentBorderColor));

        public static readonly SolidColorBrush ActiveGreen = Freeze(new SolidColorBrush(ActiveGreenColor));
        public static readonly SolidColorBrush ActiveGreenHover = Freeze(new SolidColorBrush(ActiveGreenHoverColor));
        public static readonly SolidColorBrush ActiveGreenSoft = Freeze(new SolidColorBrush(ActiveGreenSoftColor));
        public static readonly SolidColorBrush ActiveGreenBorder = Freeze(new SolidColorBrush(ActiveGreenBorderColor));

        public static readonly SolidColorBrush LockedOrange = Freeze(new SolidColorBrush(LockedOrangeColor));
        public static readonly SolidColorBrush LockedOrangeSoft = Freeze(new SolidColorBrush(LockedOrangeSoftColor));
        public static readonly SolidColorBrush LockedOrangeBorder = Freeze(new SolidColorBrush(LockedOrangeBorderColor));

        public static readonly SolidColorBrush PausedTaupe = Freeze(new SolidColorBrush(PausedTaupeColor));
        public static readonly SolidColorBrush PausedTaupeSoft = Freeze(new SolidColorBrush(PausedTaupeSoftColor));
        public static readonly SolidColorBrush PausedTaupeBorder = Freeze(new SolidColorBrush(PausedTaupeBorderColor));

        public static readonly SolidColorBrush ToggleOff = Freeze(new SolidColorBrush(ToggleOffColor));
        public static readonly SolidColorBrush White = Freeze(new SolidColorBrush(Colors.White));
        public static readonly SolidColorBrush OverlayBg = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFD, 0xFA)));
        public static readonly SolidColorBrush DotUnlit = Freeze(new SolidColorBrush(Color.FromRgb(0xE8, 0xDF, 0xD3)));

        private static SolidColorBrush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        /// <summary>
        /// Draws a plump, warm, geometrically balanced vector Cat Paw inside a 100x100 Viewbox.
        /// </summary>
        public static UIElement CreateCatPawVector(double size, Brush fillBrush)
        {
            Canvas canvas = new Canvas();
            canvas.Width = 100;
            canvas.Height = 100;

            // Left outer toe bean
            AddRotatedBean(canvas, 22, 46, 17, 22, -24, fillBrush);
            // Left inner toe bean
            AddRotatedBean(canvas, 39.5, 29, 17.5, 23, -8, fillBrush);
            // Right inner toe bean
            AddRotatedBean(canvas, 60.5, 29, 17.5, 23, 8, fillBrush);
            // Right outer toe bean
            AddRotatedBean(canvas, 78, 46, 17, 22, 24, fillBrush);

            // Soft plump palm pad (symmetrical heart-cushion path centered at X=50)
            Path palm = new Path();
            palm.Fill = fillBrush;
            palm.Data = Geometry.Parse(
                "M 50,48 " +
                "C 61,48 70,56 73,67 " +
                "C 76,77 69,85 59,84 " +
                "C 55,83.5 52.5,81.5 50,81.5 " +
                "C 47.5,81.5 45,83.5 41,84 " +
                "C 31,85 24,77 27,67 " +
                "C 30,56 39,48 50,48 Z");
            canvas.Children.Add(palm);

            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Stretch = Stretch.Uniform;
            vb.HorizontalAlignment = HorizontalAlignment.Center;
            vb.VerticalAlignment = VerticalAlignment.Center;
            vb.Child = canvas;
            return vb;
        }

        private static void AddRotatedBean(Canvas canvas, double centerX, double centerY, double width, double height, double angleDeg, Brush fill)
        {
            Ellipse el = new Ellipse();
            el.Width = width;
            el.Height = height;
            el.Fill = fill;
            el.RenderTransformOrigin = new Point(0.5, 0.5);
            el.RenderTransform = new RotateTransform(angleDeg);
            Canvas.SetLeft(el, centerX - width * 0.5);
            Canvas.SetTop(el, centerY - height * 0.5);
            canvas.Children.Add(el);
        }

        public static UIElement CreateStrokeIcon(string pathData, double size, Brush strokeBrush, double strokeThickness)
        {
            Path path = new Path();
            path.Data = Geometry.Parse(pathData);
            path.Stroke = strokeBrush;
            path.StrokeThickness = strokeThickness;
            path.StrokeStartLineCap = PenLineCap.Round;
            path.StrokeEndLineCap = PenLineCap.Round;
            path.StrokeLineJoin = PenLineJoin.Round;
            path.Fill = Brushes.Transparent;

            Canvas canvas = new Canvas();
            canvas.Width = 24;
            canvas.Height = 24;
            canvas.Children.Add(path);

            Viewbox vb = new Viewbox();
            vb.Width = size;
            vb.Height = size;
            vb.Stretch = Stretch.Uniform;
            vb.HorizontalAlignment = HorizontalAlignment.Center;
            vb.VerticalAlignment = VerticalAlignment.Center;
            vb.Child = canvas;
            return vb;
        }

        public static UIElement CreateTouchpadIcon(double size, Brush brush)
        {
            return CreateStrokeIcon(
                "M 4,6 C 4,4.9 4.9,4 6,4 L 18,4 C 19.1,4 20,4.9 20,6 L 20,18 C 20,19.1 19.1,20 18,20 L 6,20 C 4.9,20 4,19.1 4,18 Z M 4,15 L 20,15 M 12,15 L 12,20",
                size, brush, 1.7);
        }

        public static UIElement CreateMouseIcon(double size, Brush brush)
        {
            return CreateStrokeIcon(
                "M 12,3 C 8.7,3 6,5.7 6,9 L 6,15 C 6,18.3 8.7,21 12,21 C 15.3,21 18,18.3 18,15 L 18,9 C 18,5.7 15.3,3 12,3 Z M 12,7 L 12,10.5",
                size, brush, 1.7);
        }

        public static UIElement CreateCameraIcon(double size, Brush brush)
        {
            return CreateStrokeIcon(
                "M 4,7 L 8.2,7 L 9.6,4.6 L 14.4,4.6 L 15.8,7 L 20,7 C 20.8,7 21.4,7.6 21.4,8.4 L 21.4,17.6 C 21.4,18.4 20.8,19 20,19 L 4,19 C 3.2,19 2.6,18.4 2.6,17.6 L 2.6,8.4 C 2.6,7.6 3.2,7 4,7 Z M 12,9.4 C 9.9,9.4 8.2,11.1 8.2,13.2 C 8.2,15.3 9.9,17 12,17 C 14.1,17 15.8,15.3 15.8,13.2 C 15.8,11.1 14.1,9.4 12,9.4 Z",
                size, brush, 1.6);
        }

        public static UIElement CreateMinimizeIcon(double size, Brush brush)
        {
            return CreateStrokeIcon("M 6,12 L 18,12", size, brush, 1.8);
        }

        public static UIElement CreateCloseIcon(double size, Brush brush)
        {
            return CreateStrokeIcon("M 6.5,6.5 L 17.5,17.5 M 17.5,6.5 L 6.5,17.5", size, brush, 1.8);
        }
    }
}

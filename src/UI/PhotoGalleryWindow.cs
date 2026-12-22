using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CatPawLock.UI
{
    internal sealed class PhotoGalleryWindow : Window
    {
        private readonly string _directory;
        private readonly string _selectedPath;
        private readonly WrapPanel _photos;

        public PhotoGalleryWindow(string directory)
            : this(directory, string.Empty)
        {
        }

        public PhotoGalleryWindow(string directory, string selectedPath)
        {
            _directory = directory;
            _selectedPath = selectedPath ?? string.Empty;
            Title = "最近照片";
            Width = 620;
            Height = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.WindowBg;
            ResizeMode = ResizeMode.CanResize;

            DockPanel root = new DockPanel();
            TextBlock heading = new TextBlock
            {
                Text = "最近照片",
                FontFamily = Theme.MainFont,
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(18, 16, 18, 10)
            };
            DockPanel.SetDock(heading, Dock.Top);
            root.Children.Add(heading);

            ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(14, 0, 14, 14) };
            _photos = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
            scroll.Content = _photos;
            root.Children.Add(scroll);
            Content = root;
            Loaded += delegate { Refresh(); };
        }

        private void Refresh()
        {
            _photos.Children.Clear();
            string[] files = new string[0];
            try
            {
                if (_selectedPath.Length > 0)
                {
                    files = File.Exists(_selectedPath) ? new string[] { _selectedPath } : new string[0];
                }
                else if (Directory.Exists(_directory))
                {
                    files = Directory.GetFiles(_directory, "*.jpg")
                        .OrderByDescending(File.GetCreationTimeUtc)
                        .Take(40).ToArray();
                }
            }
            catch { }

            if (files.Length == 0)
            {
                _photos.Children.Add(new TextBlock { Text = "还没有照片", FontFamily = Theme.MainFont, Foreground = Theme.TextMuted, Margin = new Thickness(8, 12, 8, 8) });
                return;
            }
            for (int i = 0; i < files.Length; i++)
            {
                try
                {
                    BitmapImage image = new BitmapImage();
                    image.BeginInit();
                    image.UriSource = new Uri(files[i]);
                    image.DecodePixelWidth = _selectedPath.Length > 0 ? 800 : 170;
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.EndInit();
                    Border card = new Border { Width = _selectedPath.Length > 0 ? Math.Min(Width - 74, 540) : 180, Height = _selectedPath.Length > 0 ? 310 : 145, Margin = new Thickness(5), Padding = new Thickness(4), Background = Theme.SubtleFill, BorderBrush = Theme.BorderBrush, BorderThickness = new Thickness(1), Child = new Image { Source = image, Stretch = Stretch.Uniform } };
                    _photos.Children.Add(card);
                }
                catch { }
            }
        }
    }
}

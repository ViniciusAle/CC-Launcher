using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CobbleCrashers
{
    /// <summary>O que a janela do launcher e a do instalador têm em comum.</summary>
    static class Visual
    {
        static object Xaml(string nome)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome)) return XamlReader.Load(s);
        }

        /// <param name="arte">pasta com fundo.jpg, logo-64.png e fontes</param>
        public static Window Abrir(string xaml, string arte)
        {
            Application.Current.Resources = (ResourceDictionary)Xaml("Estilos.xaml");
            var j = (Window)Xaml(xaml);
            var fontes = new Uri(Path.Combine(arte, "fontes") + Path.DirectorySeparatorChar);
            j.FontFamily = new FontFamily(fontes, "./#Jersey 20, Segoe UI");
            ((TextBlock)j.FindName("Titulo")).FontFamily = new FontFamily(fontes, "./#Jacquard 24, Georgia");
            ((ImageBrush)j.FindName("Fundo")).ImageSource = Imagem(Path.Combine(arte, "fundo.jpg"));
            ((Image)j.FindName("Logo")).Source = j.Icon = Imagem(Path.Combine(arte, "logo-64.png"));
            j.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) j.DragMove(); };
            ((Button)j.FindName("Fechar")).Click += (s, e) => j.Close();
            ((Button)j.FindName("Minimizar")).Click += (s, e) => j.WindowState = WindowState.Minimized;
            return j;
        }

        static ImageSource Imagem(string arquivo)
        {
            var b = new BitmapImage();
            b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(arquivo); b.EndInit();
            return b;
        }
    }
}

using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AstralLauncher
{
    /// <summary>Carregamento visual compartilhado entre a janela do launcher e a do instalador.</summary>
    static class Visual
    {
        static object Xaml(string nome)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
                return XamlReader.Load(s);
        }

        /// <param name="arte">Pasta contendo fundo.jpg e logo.png</param>
        public static Window Abrir(string xaml, string arte)
        {
            Application.Current.Resources = (ResourceDictionary)Xaml("Estilos.xaml");
            var j = (Window)Xaml(xaml);
            ((ImageBrush)j.FindName("Fundo")).ImageSource = Imagem(Path.Combine(arte, "fundo.jpg"));
            var logo = Imagem(Path.Combine(arte, "logo.png"));
            ((Image)j.FindName("Logo")).Source = logo;
            j.Icon = logo;
            j.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed && !(e.OriginalSource is TextBox))
                    j.DragMove();
            };
            ((Button)j.FindName("Fechar")).Click += (s, e) => j.Close();
            ((Button)j.FindName("Minimizar")).Click += (s, e) => j.WindowState = WindowState.Minimized;
            return j;
        }

        static ImageSource Imagem(string arquivo)
        {
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.UriSource = new Uri(arquivo);
            b.EndInit();
            b.Freeze();
            return b;
        }
    }
}

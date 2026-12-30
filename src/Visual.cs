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
            var bannerCache = Path.Combine(arte, "banner-cache.jpg");
            var fundoInicial = File.Exists(bannerCache) ? bannerCache : Path.Combine(arte, "fundo.jpg");
            var fundo = j.FindName("Fundo") as ImageBrush;
            if (fundo != null && File.Exists(fundoInicial))
                fundo.ImageSource = CarregarImagem(fundoInicial);

            var logo = CarregarImagem(Path.Combine(arte, "logo.png"));
            var imgLogo = j.FindName("Logo") as Image;
            if (imgLogo != null) imgLogo.Source = logo;

            var tituloPath = Path.Combine(arte, "titulo.png");
            var imgTitulo = j.FindName("TituloImg") as Image;
            if (imgTitulo != null && File.Exists(tituloPath))
                imgTitulo.Source = CarregarImagem(tituloPath);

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

        /// <summary>Carrega imagem em memória sem manter o arquivo travado em disco.</summary>
        public static ImageSource CarregarImagem(string arquivo)
        {
            var bytes = File.ReadAllBytes(arquivo);
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = new MemoryStream(bytes);
            b.EndInit();
            b.Freeze();
            return b;
        }
    }
}

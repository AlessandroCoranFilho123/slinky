using System.Threading;
using Microsoft.UI.Xaml;

namespace SlinkyNotes.UITests
{
    /// <summary>
    /// Application WinUI mínima para testes de UI. Cria uma Window vazia
    /// para que controles (ex.: NotePage) tenham um XamlRoot válido quando
    /// instanciados nos testes.
    /// </summary>
    public sealed class TestApp : Application
    {
        private static ManualResetEvent? _started;

        public TestApp()
        {
            // Cria uma Window ativa para estabelecer o XamlRoot necessário
            // pelos controles WinUI (TextBox, ContentDialog, etc.).
            var window = new Window
            {
                Content = new Microsoft.UI.Xaml.Controls.Grid()
            };
            window.Activate();

            _started?.Set();
        }

        internal static void SetStartedEvent(ManualResetEvent started) => _started = started;

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            // Não abre janela adicional: a janela do construtor já está ativa.
        }
    }
}

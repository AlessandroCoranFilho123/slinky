using System;
using System.Threading;
using Microsoft.UI.Xaml;
using Xunit;

namespace SlinkyNotes.UITests
{
    /// <summary>
    /// Fixture de inicialização do WinUI para testes de UI. Inicia o
    /// <see cref="Application"/> WinUI em uma thread STA separada (via
    /// <see cref="Application.Start"/>, que é o único meio de registrar as
    /// classes WinRT fora de um pacote MSIX) e expõe a <see cref="Window"/>
    /// ativa com um <see cref="UIElement.XamlRoot"/> válido.
    ///
    /// WinUI Application é singleton por processo: a inicialização é feita uma
    /// única vez e a paralelização de testes é desabilitada no csproj.
    /// </summary>
    public sealed class UITestFixture : IDisposable
    {
        private static readonly object _sync = new();
        private static bool _initialized;

        public static UITestFixture Current { get; private set; } = null!;

        private readonly Thread _uiThread = null!;
        private readonly Window _window;

        public Window Window => _window;

        public UITestFixture()
        {
            lock (_sync)
            {
                if (!_initialized)
                {
                    var started = new ManualResetEvent(false);
                    TestApp.SetStartedEvent(started);

                    _uiThread = new Thread(_ =>
                    {
                        // Application.Start inicia o loop de mensagens WinUI e não
                        // retorna; a thread roda em background para não bloquear os testes.
                        Application.Start(_ => new TestApp());
                    })
                    {
                        IsBackground = true
                    };
                    _uiThread.SetApartmentState(ApartmentState.STA);
                    _uiThread.Start();

                    if (!started.WaitOne(TimeSpan.FromSeconds(15)))
                    {
                        throw new TimeoutException("WinUI Application não inicializou em 15 s.");
                    }

                    _initialized = true;
                }
            }

            _window = Window.Current ?? throw new InvalidOperationException("Window.Current não disponível.");
            Current = this;
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}

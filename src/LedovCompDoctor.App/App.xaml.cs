using System.Text;
using System.Windows;

namespace LedovCompDoctor.App
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Регистрация OEM-кодировок (CP866 / Windows-1251) для корректного чтения вывода утилит Windows
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            base.OnStartup(e);
        }
    }
}

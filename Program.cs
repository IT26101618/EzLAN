using System.Windows.Forms;

namespace EzLAN;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "EzLAN_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("EzLAN is already running.", "EzLAN");
            return;
        }

        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => MessageBox.Show(e.Exception.Message, "EzLAN");

        Application.Run(new MainForm());
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using BirdGame.Common;

namespace BirdGame.Launcher
{
    /// <summary>
    /// BIRD GAME LAUNCHER entry point. First launch → setup wizard; afterwards → main screen.
    /// Automation flags (CI screenshots): --data-dir DIR, --screenshot FILE (main screen),
    /// --screenshot-wizard STEP FILE (wizard page 0-4), --lang en|ru|uk.
    /// </summary>
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string installDir = AppDomain.CurrentDomain.BaseDirectory;
            string shot = null, wizardShot = null, lang = null; int wizardStep = 0;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--data-dir" && i + 1 < args.Length) GamePaths.OverrideDataDirectory(args[++i]);
                else if (args[i] == "--screenshot" && i + 1 < args.Length) shot = args[++i];
                else if (args[i] == "--screenshot-wizard" && i + 2 < args.Length) { int.TryParse(args[++i], out wizardStep); wizardShot = args[++i]; }
                else if (args[i] == "--lang" && i + 1 < args.Length) lang = args[++i];
            }
            Application.ThreadException += (s, e) => ShowError(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => ShowError(e.ExceptionObject as Exception);

            GameSettings settings;
            try { settings = GameSettings.Load(); }
            catch (Exception ex) { ShowError(ex); settings = new GameSettings(); }
            if (lang != null) settings.Language = lang;
            Localization.Current = settings.Language;

            if (wizardShot != null) return Capture(new SetupWizardForm(installDir, settings), wizardShot, wizardStep);
            if (shot != null) return Capture(new MainForm(installDir, settings), shot, -1);

            if (!settings.FirstRunCompleted)
            {
                using (var wizard = new SetupWizardForm(installDir, settings))
                    if (wizard.ShowDialog() != DialogResult.OK) return 0;
                Localization.Current = settings.Language;
            }
            Application.Run(new MainForm(installDir, settings));
            return 0;
        }

        static int Capture(Form form, string path, int wizardStep)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(0, 0);
            form.Show();
            var wiz = form as SetupWizardForm;
            if (wiz != null && wizardStep > 0) wiz.GoToStep(wizardStep);
            // let background checks finish and controls paint
            var until = DateTime.Now.AddSeconds(wizardStep == 1 || wizardStep == 4 ? 12 : 2);
            while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(30); }
            using (var bmp = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                bmp.Save(path, ImageFormat.Png);
            }
            form.Close();
            return 0;
        }

        static void ShowError(Exception ex)
        {
            try { MessageBox.Show(ex == null ? "Unknown error" : ex.ToString(), "BIRD GAME LAUNCHER", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch (Exception) { }
        }
    }
}

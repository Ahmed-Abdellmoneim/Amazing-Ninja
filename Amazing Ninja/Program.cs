using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Amazing_Ninja
{
    internal static class Program
    {
        /// <summary>
        /// Entry point. Pass --autoplay to let the computer play (used to record the demo).
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string assets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
            SpriteBank sprites;
            try
            {
                sprites = new SpriteBank(assets);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load the game images from:\n" + assets + "\n\n" + ex.Message +
                    "\n\nKeep the Assets folder next to \"Amazing Ninja.exe\".", "Amazing Ninja",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            bool autoplay = args.Any(a => a.Equals("--autoplay", StringComparison.OrdinalIgnoreCase));
            using (sprites)
                Application.Run(new GameForm(sprites, autoplay));
        }
    }
}

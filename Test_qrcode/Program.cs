using System;
using System.Diagnostics;
using System.Windows.Forms;
using Common.QRCode;
using System.Timers;
using Common.Tools;
using Common;
using Common.Maths;

namespace Test_qrcode
{
    internal static class Program
    {
        /// <summary>
        /// Punto di ingresso principale dell'applicazione.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Form1());
        }
    }
}

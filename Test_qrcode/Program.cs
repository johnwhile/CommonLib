using System;
using System.Diagnostics;
using System.Windows.Forms;
using Common.QRCode;
using System.Timers;
using Common.Tools;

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
            int[] buffer = new int[1024];
            byte[] copy = new byte[600];
            copy[0] = 1;
            copy[4] = 2;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Form1());
        }
    }
}

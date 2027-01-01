
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

using Common;
using Common.QRCode;
using Common.Tools;

using System.Diagnostics;

namespace Test_qrcode
{
    public partial class Form1 : Form
    {
        QRCode qr;
        SolidBrush color;
        public Form1()
        {
            InitializeComponent();
            
            string text = "HELLO WORLD";

            var mode = QRCode.GetSmallerCodeMode(text);
            var version = QRCode.GetMinVersion(text, mode, ErrorCorrection.Q);
            qr = new QRCode(version);
            qr.Write("HELLO WORLD", mode);

        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int size = 10;

            int Dim = qr.Dim;

            for (int i = 0; i < Dim; i++)
                for (int j = 0; j < Dim; j++)
                    e.Graphics.DrawRectangle(Pens.LightGray, (j + 1) * size, (i + 1) * size, size, size);


            for (int i = 0; i < Dim; i++)
                for (int j = 0; j < Dim; j++)
                {
                    if (qr.matrix.IsUsed(i, j))
                        e.Graphics.FillRectangle(Brushes.Blue, (j + 1) * size, (i + 1) * size, size, size);
                    if (qr.matrix[i, j])
                        e.Graphics.FillRectangle(Brushes.Black, (j + 1) * size, (i + 1) * size, size, size);
                }

            for (int i = 0; i < Dim; i++)
                e.Graphics.DrawString(i.ToString(), SystemFonts.DefaultFont, Brushes.Blue, 0, (i + 1) * size+2);
            for (int j = 0; j < Dim; j++)
                e.Graphics.DrawString(j.ToString(), SystemFonts.DefaultFont, Brushes.Blue, (j + 1) * size+2, 0);

            //e.Graphics.DrawImage(map, 0, 0);

        }
    }
}

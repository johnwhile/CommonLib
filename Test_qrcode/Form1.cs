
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

        public Form1()
        {
            InitializeComponent();

            qr = new QRCode(1);

            Debug.WriteLine(qr.Matrix.ToExtendedString());
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int size = 20;
            for(int i = 0; i< qr.Matrix.Height; i++)
                for(int j=0;j< qr.Matrix.Width;j++)
                {
                    e.Graphics.DrawRectangle(Pens.LightGray, i * size, j * size, size, size);
                    if (qr.Matrix[i,j])
                        e.Graphics.FillRectangle(Brushes.Black, i * size, j * size, size, size);
                }



            //e.Graphics.DrawImage(map, 0, 0);

        }
    }
}

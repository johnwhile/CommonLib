
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

using Common;
using Common.QRCode;
using Common.Tools;

namespace Test_qrcode
{
    public partial class Form1 : Form
    {
        QRCode qr = new QRCode(1);
        Bitmap map;
        public Form1()
        {
            InitializeComponent();
            map = BitArray2.SaveAsGrayBitmap(qr.Matrix);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            e.Graphics.DrawImage(map, 0, 0);

        }
    }
}

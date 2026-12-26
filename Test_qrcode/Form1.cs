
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
        Bitmap map;
        public Form1()
        {
            InitializeComponent();

            BitStream2 stream = new BitStream2(6, 6);

            stream[0,0] = true;
            stream[5,5] = true;

            Debug.WriteLine(stream.ToExtendedString());




            map = BitArray2.SaveAsGrayBitmap(qr.Matrix);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            e.Graphics.DrawImage(map, 0, 0);

        }
    }
}

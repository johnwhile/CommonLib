using System;
using Common;
using Common.Tools;

namespace Common.QRCode
{
    public enum QRCodeMode
    {
        Numeric,
        Alphanumeric,
        Byte,
        Kanji,
        ECI,
        SA,
        FNC1
    }

    public enum ErrorCorrectionLevel
    {
        L,
        M,
        Q,
        H
    }

    public class QRCode
    {
        public const int MaxVersion = 40;
        public static int GetDimension(int version) => 21 + (version - 1) * 4;
        public static readonly char[] Numeric = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
        public static readonly char[] Alphabet = new char[] { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'W', 'X', 'Y', 'Z', ' ', '$', '%', '*', '+', '-', '.', '/', ':' };
        private static readonly BitArray2 FindPattern;
        public readonly BitArray2 Matrix;
        
        static QRCode()
        {


        }


        void Draw8BitRow(int ioffset, int joffset, byte stream)
        {
            for (int j = 7; j>=0; j--)
            {
                bool bit = (stream & (1 << j)) > 0;
                Matrix[ioffset, joffset + 7 - j] = bit;
            }
        }

        void DrawFinderPatterns()
        {
            int i = Matrix.Height - 8;
            int j = Matrix.Width - 8;

            //top left
            Draw8BitRow(0, 0, 0b_11111110);
            Draw8BitRow(1, 0, 0b_10000010);
            Draw8BitRow(2, 0, 0b_10111010);
            Draw8BitRow(3, 0, 0b_10111010);
            Draw8BitRow(4, 0, 0b_10111010);
            Draw8BitRow(5, 0, 0b_10000010);
            Draw8BitRow(6, 0, 0b_11111110);
            Draw8BitRow(7, 0, 0b_00000000);


            //top right
            Draw8BitRow(0, j, 0b_01111111);
            Draw8BitRow(1, j, 0b_01000001);
            Draw8BitRow(2, j, 0b_01011101);
            Draw8BitRow(3, j, 0b_01011101);
            Draw8BitRow(4, j, 0b_01011101);
            Draw8BitRow(5, j, 0b_01000001);
            Draw8BitRow(6, j, 0b_01111111);
            Draw8BitRow(7, j, 0b_00000000);



            //bottom left
            Draw8BitRow(i + 0, 0, 0b_00000000);
            Draw8BitRow(i + 1, 0, 0b_11111110);
            Draw8BitRow(i + 2, 0, 0b_10000010);
            Draw8BitRow(i + 3, 0, 0b_10111010);
            Draw8BitRow(i + 4, 0, 0b_10111010);
            Draw8BitRow(i + 5, 0, 0b_10111010);
            Draw8BitRow(i + 6, 0, 0b_10000010);
            Draw8BitRow(i + 7, 0, 0b_11111110);

            return;

        }

        public QRCode(int version)
        {
            int dim = GetDimension(version);
            Matrix = new BitArray2(dim, dim);

            DrawFinderPatterns();
        }


    }
}

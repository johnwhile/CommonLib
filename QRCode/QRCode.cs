using Common;
using Common.Tools;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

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

    /// <summary>
    /// 2 bit
    /// </summary>
    public enum ErrorCorrection : byte
    {
        L = 1,
        M = 0,
        Q = 3,
        H = 2
    }
    /// <summary>
    /// (3 bit)<br/>
    /// 8 QR Mask Patterns<br/>
    /// <seealso cref="https://commons.wikimedia.org/wiki/File:QR_Code_Mask_Patterns.svg"/>
    /// </summary>
    public enum MaskPattern : byte
    {
        Zero,
        One,
        Two,
        Three,
        Four,
        Five,
        Six,
        Seven
    }

    public class QRCode
    {
        public MaskPattern MaskPatternLevel = MaskPattern.Four;
        public ErrorCorrection ErrorCorrectionLevel = ErrorCorrection.L;

        //public readonly BitArray2 Matrix;
        public readonly bool[,] matrix;
        public readonly bool[,] drawed;
        public readonly int Dim = 0;
        public readonly int Version = 0;
        #region Constants
        public const int MinVersion = 1;
        public const int MaxVersion = 40;

        static readonly char[] Numeric = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
        static readonly char[] Alphabet = new char[] { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'W', 'X', 'Y', 'Z', ' ', '$', '%', '*', '+', '-', '.', '/', ':' };

        delegate bool MaskPatternDelegate(int i, int j);
        static readonly MaskPatternDelegate[] MaskPatterns = new MaskPatternDelegate[]
        {
            new MaskPatternDelegate((i,j)=> (i+j)%2 == 0),
            new MaskPatternDelegate((i,j)=> i%2 == 0),
            new MaskPatternDelegate((i,j)=> j%3 == 0),
            new MaskPatternDelegate((i,j)=> (i+j)%3 == 0),
            new MaskPatternDelegate((i,j)=> (i/2+j/3)%2 == 0),
            new MaskPatternDelegate((i,j)=> ((i*j)%2 + (i*j)%3) == 0),
            new MaskPatternDelegate((i,j)=> ((i*j)%3 + i*j)%2 == 0),
            new MaskPatternDelegate((i,j)=> ((i*j)%3 + i+j)%2==0 ),
        };

        /// <summary>
        /// (15 bit) mash 0x7FFF<br/>
        /// 32 precomputed data
        /// </summary>
        static readonly int[] FormatInformationStrings = new int[]
        {
            0b_101010000010010, //M0
            0b_101000100100101,
            0b_101111001111100,
            0b_101101101001011,
            0b_100010111111001,
            0b_100000011001110,
            0b_100111110010111,
            0b_100101010100000, //M7
            0b_111011111000100, //L0
            0b_111001011110011,
            0b_111110110101010,
            0b_111100010011101,
            0b_110011000101111,
            0b_110001100011000,
            0b_110110001000001,
            0b_110100101110110, //L7
            0b_001011010001001, //H0
            0b_001001110111110,
            0b_001110011100111,
            0b_001100111010000,
            0b_000011101100010,
            0b_000001001010101,
            0b_000110100001100,
            0b_000100000111011, //H7
            0b_011010101011111, //Q0
            0b_011000001101000,
            0b_011111100110001,
            0b_011101000000110,
            0b_010010010110100,
            0b_010000110000011,
            0b_010111011011010,
            0b_010101111101101, //Q7
        };

        /// <summary>
        /// The size of a QR code is represented by a number called the version number.
        /// Codes that are version 7 and larger must include two 6x3 rectangular blocks
        /// that contain the version information string<br/>
        /// <br/>
        /// 18 bit, = VersionInformationString[int version]<br/>
        /// use version 0  as mask (0x3FFFF)<br/>
        /// valid from version 7 to 40
        /// </summary>
        static readonly int[] VersionInformationStrings = new int[]
        {
            0b_111111111111111111,0,0,0,0,0,
            0b_000111110010010100, //V7
            0b_001000010110111100,
            0b_001001101010011001,
            0b_001010010011010011,
            0b_001011101111110110,
            0b_001100011101100010,
            0b_001101100001000111,
            0b_001110011000001101,
            0b_001111100100101000,
            0b_010000101101111000,
            0b_010001010001011101,
            0b_010010101000010111,
            0b_010011010100110010,
            0b_010100100110100110,
            0b_010101011010000011,
            0b_010110100011001001,
            0b_010111011111101100,
            0b_011000111011000100,
            0b_011001000111100001,
            0b_011010111110101011,
            0b_011011000010001110,
            0b_011100110000011010,
            0b_011101001100111111,
            0b_011110110101110101,
            0b_011111001001010000,
            0b_100000100111010101,
            0b_100001011011110000,
            0b_100010100010111010,
            0b_100011011110011111,
            0b_100100101100001011,
            0b_100101010000101110,
            0b_100110101001100100,
            0b_100111010101000001,
            0b_101000110001101001//v40
        };
        #endregion


        static readonly byte[,] AlignmentPatternLocations = new byte[,]
        {
            { 0, 0, 0, 0, 0, 0, 0},
            { 6,18, 0, 0, 0, 0, 0},
            { 6,22, 0, 0, 0, 0, 0},
            { 6,26, 0, 0, 0, 0, 0},
            { 6,30, 0, 0, 0, 0, 0},
            { 6,34, 0, 0, 0, 0, 0},
            { 6,22,38, 0, 0, 0, 0},
            { 6,24,42, 0, 0, 0, 0},
            { 6,26,46, 0, 0, 0, 0},
            { 6,28,50, 0, 0, 0, 0},
            { 6,30,54, 0, 0, 0, 0},
            { 6,32,58, 0, 0, 0, 0},
            { 6,34,62, 0, 0, 0, 0},
            { 6,26,46,66, 0, 0, 0},
            { 6,26,48,70, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0},
            { 6, 0, 0, 0, 0, 0, 0}
/*
QR Version 16   6   26  50  74
QR Version 17   6   30  54  78
QR Version 18   6   30  56  82
QR Version 19   6   30  58  86
QR Version 20   6   34  62  90
QR Version 21   6   28  50  72  94
QR Version 22   6   26  50  74  98
QR Version 23   6   30  54  78  102
QR Version 24   6   28  54  80  106
QR Version 25   6   32  58  84  110
QR Version 26   6   30  58  86  114
QR Version 27   6   34  62  90  118
QR Version 28   6   26  50  74  98  122
QR Version 29   6   30  54  78  102 126
QR Version 30   6   26  52  78  104 130
QR Version 31   6   30  56  82  108 134
QR Version 32   6   34  60  86  112 138
QR Version 33   6   30  58  86  114 142
QR Version 34   6   34  62  90  118 146
QR Version 35   6   30  54  78  102 126 150
QR Version 36   6   24  50  76  102 128 154
QR Version 37   6   28  54  80  106 132 158
QR Version 38   6   32  58  84  110 136 162
QR Version 39   6   26  54  82  110 138 166
QR Version 40   6   30  58  86  114 142 170
*/
        };


        public bool this[int i, int j]
        {
            get => matrix[i, j];
            set { matrix[i, j] = value; drawed[i, j] = true; }
        }


        /// <summary>
        /// version, from <see cref="MinVersion"/> 1 to <see cref="MaxVersion"/> 40
        /// </summary>
        /// <param name="version"></param>
        public QRCode(int version)
        {
            Version = version;
            Dim = GetDimension(version);
            //15bit
            ushort formatstring = (ushort)(GetFormatInformationString(ErrorCorrection.L, MaskPattern.Four) & 0x3FFFF);

            matrix = new bool[Dim, Dim];
            drawed = new bool[Dim, Dim];

            DrawFinderPattern(0, 0);
            DrawFinderPattern(0, Dim - 7);
            DrawFinderPattern(Dim - 7, 0);
            DrawSeparators();
            DrawTimingPatterns();
            DrawDarkModule();
            DrawAlignmentPatterns();

            if (version<7)
                DrawFormatStringSub7(formatstring);
            else
                DrawFormatStringOver7(formatstring);
        }

        #region static functions
        /// <summary>
        /// </summary>
        /// <param name="errorLevel">2 bit</param>
        /// <param name="maskPattern">3 bit</param>
        byte GetFiveBitFormat(ErrorCorrection errorLevel, MaskPattern maskPattern) => (byte)(((byte)errorLevel & 3) << 3 | ((byte)maskPattern & 7));
        ushort GetFormatInformationString(ErrorCorrection errorLevel, MaskPattern maskPattern)
        {
            ushort Polynomial_FS = 0b_10100110111;
            ushort Polynomial_MS = 0b_101010000010010;

            ushort fivebit = (ushort)(GetFiveBitFormat(ErrorCorrection.L, MaskPattern.Four) & 0x1F);

            //11000000000000
            int paddedfivebit = fivebit << 10;
            //10100110111000 
            int polynomial = Polynomial_FS << 3;
            //0001 1001 1011 1000
            int first = fivebit ^ polynomial;


            string name = errorLevel.ToString() + ((int)maskPattern).ToString();

            return (ushort)(FormatInformationStrings[fivebit] & 0x3FFFF);
        }
        int GetDimension(int version) => 21 + (version - 1) * 4;
        void DrawRow(byte bits, int count, int ioffset, int joffset)
        {
            for (int k = count - 1; k >= 0; k--)
                this[ioffset, joffset + count - 1 - k] = (bits & (1 << k)) > 0;
            ioffset++;
        }

        void DrawFinderPattern(int i, int j)
        {
            DrawRow(0b_1111111, 7, i++, j);
            DrawRow(0b_1000001, 7, i++, j);
            DrawRow(0b_1011101, 7, i++, j);
            DrawRow(0b_1011101, 7, i++, j);
            DrawRow(0b_1011101, 7, i++, j);
            DrawRow(0b_1000001, 7, i++, j);
            DrawRow(0b_1111111, 7, i++, j);
        }

        void DrawAlignmentPatterns()
        {
            int v = Version - 1;
            int last = 0;
            while (AlignmentPatternLocations[v, last] > 0) last++;
            last--;

            for (int i = 0; i <= last; i++)
                for (int j = 0; j <= last; j++)
                {
                    //avoid overlap
                    if (i == 0 && j == 0) continue;
                    if (i == 0 && j == last) continue;
                    if (i == last && j == 0) continue;


                    int ci = AlignmentPatternLocations[v, i];
                    int cj = AlignmentPatternLocations[v, j];
                    DrawAlignmentPattern(ci, cj);
                }
        }


        void DrawAlignmentPattern(int ci, int cj)
        {
            this[ci, cj] = true;
            ci -= 2;
            cj -= 2;
            for (int k = 0; k < 5; k++)
                this[ci + k, cj] = this[ci + k, cj + 4] =
                this[ci, cj + k] = this[ci + 4, cj + k] = true;
        }
        void DrawSeparators()
        {
            for (int k = 0; k < 8; k++) 
                this[k, 7] = this[Dim - 8 + k, 7] = this[k, Dim - 8] = 
                this[7, k] = this[7, Dim - 8 + k] = this[Dim - 8, k] = false;
        }
        void DrawTimingPatterns()
        {
            bool bit = true;
            for (int k = 8; k < Dim - 8; k++, bit = !bit)
                this[6, k] = this[k, 6] = bit;
        }
        void DrawDarkModule()
        {
            this[Dim - 8, 8] = true;
        }
        void DrawFormatStringSub7(ushort fstring)
        {
            int k = 0;
            bool consume(int m) => (fstring & (1 << m)) > 0;
            this[0, 8] = this[8, Dim - 1] = consume(k++);
            this[1, 8] = this[8, Dim - 2] = consume(k++);
            this[2, 8] = this[8, Dim - 3] = consume(k++);
            this[3, 8] = this[8, Dim - 4] = consume(k++);
            this[4, 8] = this[8, Dim - 5] = consume(k++);
            this[5, 8] = this[8, Dim - 6] = consume(k++);
            this[7, 8] = this[8, Dim - 7] = consume(k++);
            this[8, 8] = this[8, Dim - 8] = consume(k++);
            this[8, 7] = this[Dim - 7, 8] = consume(k++);
            this[8, 5] = this[Dim - 6, 8] = consume(k++);
            this[8, 4] = this[Dim - 5, 8] = consume(k++);
            this[8, 3] = this[Dim - 4, 8] = consume(k++);
            this[8, 2] = this[Dim - 3, 8] = consume(k++);
            this[8, 1] = this[Dim - 2, 8] = consume(k++);
            this[8, 0] = this[Dim - 1, 8] = consume(k++);
        }
        void DrawFormatStringOver7(ushort fstring)
        {
        }
        
        void DrawMaskPattern(int pattern)
        {
            for (int i = 0; i < Dim; i++)
                for (int j = 0; j < Dim; j++)
                    this[i, j] = MaskPatterns[pattern](i, j);
        }
        #endregion
    }
}

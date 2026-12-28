using Common;
using Common.Tools;
using System;
using System.Linq.Expressions;
using System.Threading.Tasks;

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
        public delegate bool MaskPatternDelegate(int i, int j);

        public const int MinVersion = 1;
        public const int MaxVersion = 40;

        public static int GetDimension(int version) => 21 + (version - 1) * 4;
        public static readonly char[] Numeric = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9' };
        public static readonly char[] Alphabet = new char[] { 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'W', 'X', 'Y', 'Z', ' ', '$', '%', '*', '+', '-', '.', '/', ':' };
        private static readonly BitArray2 FindPattern;
        
        public readonly BitArray2 Matrix;


        MaskPatternDelegate[] MaskPatterns = new MaskPatternDelegate[]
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
        public int[] FormatInformationStrings = new int[]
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
        public int[] VersionInformationStrings = new int[]
        {
            0b_111111111111111111,
            0,0,0,0,0,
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









        public MaskPattern MaskPatternLevel = MaskPattern.Four;

        public ErrorCorrection ErrorCorrectionLevel = ErrorCorrection.L;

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


        void DrawMaskPattern(int pattern)
        {
            for (int i=0;i<Matrix.Height;i++)
                for(int j=0;j<Matrix.Width;j++)
                    Matrix[i, j] = MaskPatterns[pattern](i, j);
        }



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

        /// <summary>
        /// version, from <see cref="MinVersion"/> 1 to <see cref="MaxVersion"/> 40
        /// </summary>
        /// <param name="version"></param>
        public QRCode(int version)
        {
            int D = GetDimension(version);
            Matrix = new BitArray2(D, D);
            //----------------------------------
            //     Draw Finder Patterns
            //----------------------------------
            int d = D - 8;
            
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
            Draw8BitRow(0, d, 0b_01111111);
            Draw8BitRow(1, d, 0b_01000001);
            Draw8BitRow(2, d, 0b_01011101);
            Draw8BitRow(3, d, 0b_01011101);
            Draw8BitRow(4, d, 0b_01011101);
            Draw8BitRow(5, d, 0b_01000001);
            Draw8BitRow(6, d, 0b_01111111);
            Draw8BitRow(7, d, 0b_00000000);

            //bottom left
            Draw8BitRow(d + 0, 0, 0b_00000000);
            Draw8BitRow(d + 1, 0, 0b_11111110);
            Draw8BitRow(d + 2, 0, 0b_10000010);
            Draw8BitRow(d + 3, 0, 0b_10111010);
            Draw8BitRow(d + 4, 0, 0b_10111010);
            Draw8BitRow(d + 5, 0, 0b_10111010);
            Draw8BitRow(d + 6, 0, 0b_10000010);
            Draw8BitRow(d + 7, 0, 0b_11111110);
            

            //----------------------------------
            //     DrawFinderPatterns
            //----------------------------------

            //top linea tratteggiata
            for (int j = 8; j < d; j += 2) Matrix[6, j] = true;
            //left linea tratteggiata
            for (int i = 8; i < d; i += 2) Matrix[i, 6] = true;

            Matrix[D - 8, 8] = true;

            //----------------------------------
            //     Draw Format String
            //----------------------------------
            //15bit
            int formatstring = GetFormatInformationString(ErrorCorrection.L, MaskPattern.Four) & 0x3FFFF;

            int k = 0;
            bool consume(int m) => (formatstring & (1 << m)) > 0;
            Matrix[0, 8] = Matrix[8, D - 1] = consume(k++);
            Matrix[1, 8] = Matrix[8, D - 2] = consume(k++);
            Matrix[2, 8] = Matrix[8, D - 3] = consume(k++);
            Matrix[3, 8] = Matrix[8, D - 4] = consume(k++);
            Matrix[4, 8] = Matrix[8, D - 5] = consume(k++);
            Matrix[5, 8] = Matrix[8, D - 6] = consume(k++);
            Matrix[7, 8] = Matrix[8, D - 7] = consume(k++);
            Matrix[8, 8] = Matrix[8, D - 8] = consume(k++);
            Matrix[8, 7] = Matrix[D - 7, 8] = consume(k++);
            Matrix[8, 5] = Matrix[D - 6, 8] = consume(k++);
            Matrix[8, 4] = Matrix[D - 5, 8] = consume(k++);
            Matrix[8, 3] = Matrix[D - 4, 8] = consume(k++);
            Matrix[8, 2] = Matrix[D - 3, 8] = consume(k++);
            Matrix[8, 1] = Matrix[D - 2, 8] = consume(k++);
            Matrix[8, 0] = Matrix[D - 1, 8] = consume(k++);

        }


    }
}

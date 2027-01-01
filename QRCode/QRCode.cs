using Common;
using Common.Tools;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Common.QRCode
{
    public enum CodeMode
    {
        Numeric = 0,
        Alphanumeric = 1,
        Byte = 2,
        Kanji = 3,
        ECI,
        SA,
        FNC1
    }   

    /// <summary>
    /// 2 bit in order: MLHQ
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


    /// <summary>
    /// </summary>
    public class QRMatrix
    {
        public readonly int Dim = 0;

        int[] bitsBuffer;
        int[] usedBuffer;

        public QRMatrix(int dim)
        {
            Dim = dim;
            int t_size = Marshal.SizeOf<int>();
            int size = (dim * dim + t_size - 1) / t_size;
            bitsBuffer = new int[size];
            usedBuffer = new int[size];
        }

        bool get(int[] buffer, int bit) => get(buffer, bit / 32, bit % 32);
        void set(int[] buffer, int bit, bool value) => set(buffer, bit / 32, bit % 32, value);
        bool get(int[] buffer, int chuck, int offset) => (buffer[chuck] & (1 << offset)) != 0;
        void set(int[] buffer, int chuck, int offset, bool value)
        {
            if (value) buffer[chuck] |= 1 << offset;
            else buffer[chuck] &= ~(1 << offset);
        }

        /// <summary>
        /// Get White or Black module
        /// </summary>
        public bool this[int i, int j]
        {
            get => get(bitsBuffer, i * Dim + j);
            set => set(bitsBuffer, i * Dim + j, value);

        }
        public void MarkUsed(int i, int j, bool isused = true) => set(usedBuffer, i * Dim + j, isused);
        public bool IsUsed(int i, int j) => get(usedBuffer, i * Dim + j);
    }

    public class QRCode
    {
        public const int MinVersion = 1;
        public const int MaxVersion = 40;

        public QRMatrix matrix { get; private set; }
        public CodeMode CodeModeLevel { get; private set; } = CodeMode.Byte;
        public MaskPattern MaskPatternLevel { get; private set; } = MaskPattern.Four;
        public ErrorCorrection ErrorCorrectionLevel { get; private set; } = ErrorCorrection.M;
        /// <summary>
        /// From 21 to 144, 0 for undefined, calculted from <see cref="Version"/>
        /// </summary>
        public int Dim { get; private set; } = 0;
        /// <summary>
        /// From <see cref="MinVersion"/>=1 to <see cref="MaxVersion"/>=40, 0 for undefined
        /// </summary>
        public int Version { get; private set; } = 0;
        
        #region Constants

        static readonly char[] Alphanumeric = new char[] { '0', '1', '2', '3', '4', '5', '6', '7', '8', '9', 'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'W', 'X', 'Y', 'Z', ' ', '$', '%', '*', '+', '-', '.', '/', ':' };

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
        
        static readonly byte[,] AlignmentPatternLocations = new byte[,]
        {
            { 6,  0,  0,  0,   0,   0, 0}, //not used
            { 6, 18,  0,  0,   0,   0, 0},
            { 6, 22,  0,  0,   0,   0, 0},
            { 6, 26,  0,  0,   0,   0, 0},
            { 6, 30,  0,  0,   0,   0, 0},
            { 6, 34,  0,  0,   0,   0, 0},
            { 6, 22, 38,  0,   0,   0, 0},
            { 6, 24, 42,  0,   0,   0, 0},
            { 6, 26, 46,  0,   0,   0, 0},
            { 6, 28, 50,  0,   0,   0, 0},
            { 6, 30, 54,  0,   0,   0, 0},
            { 6, 32, 58,  0,   0,   0, 0},
            { 6, 34, 62,  0,   0,   0, 0},
            { 6, 26, 46, 66,   0,   0, 0},
            { 6, 26, 48, 70,   0,   0, 0},
            { 6, 26, 50, 74,   0,   0, 0},
            { 6, 30, 54, 78,   0,   0, 0},
            { 6, 30, 56, 82,   0,   0, 0},
            { 6, 30, 58, 86,   0,   0, 0},
            { 6, 34, 62, 90,   0,   0, 0},
            { 6, 28, 50, 72,  94,   0, 0},
            { 6, 26, 50, 74,  98,   0, 0},
            { 6, 30, 54, 78, 102,   0, 0},
            { 6, 28, 54, 80, 106,   0, 0},
            { 6, 32, 58, 84, 110,   0, 0},
            { 6, 30, 58, 86, 114,   0, 0},
            { 6, 34, 62, 90, 118,   0, 0},
            { 6, 26, 50, 74,  98, 122, 0},
            { 6, 30, 54, 78, 102, 126, 0},
            { 6, 26, 52, 78, 104, 130, 0},
            { 6, 30, 56, 82, 108, 134, 0},
            { 6, 34, 60, 86, 112, 138, 0},
            { 6, 30, 58, 86, 114, 142, 0},
            { 6, 34, 62, 90, 118, 146, 0},
            { 6, 30, 54, 78, 102, 126, 150},
            { 6, 24, 50, 76, 102, 128, 154},
            { 6, 28, 54, 80, 106, 132, 158},
            { 6, 32, 58, 84, 110, 136, 162},
            { 6, 26, 54, 82, 110, 138, 166},
            { 6, 30, 58, 86, 114, 142, 170}
        };

        /// <summary>
        /// Version, EC, TotalData, EC Codewords Per Block, N Blocks group 1, Data1, N Blocks group 2, Data2
        /// </summary>
        public static readonly ushort[,] ErrorCorrectionCode = new ushort[160,8]
        {
            {  1, 0, 16, 10,  1, 16,  0,  0 },
            {  1, 1, 19,  7,  1, 19,  0,  0 },
            {  1, 2,  9, 17,  1,  9,  0,  0 },
            {  1, 3, 13, 13,  1, 13,  0,  0 },

            {  2, 0, 28, 16,  1, 28,  0,  0 },
            {  2, 1, 34, 10,  1, 34,  0,  0 },
            {  2, 2, 16, 28,  1, 16,  0,  0 },
            {  2, 3, 22, 22,  1, 22,  0,  0 },

            {  3, 0, 44, 26,  1, 44,  0,  0 },
            {  3, 1, 55, 15,  1, 55,  0,  0 },
            {  3, 2, 26, 22,  2, 13,  0,  0 },
            {  3, 3, 34, 18,  2, 17,  0,  0 },

            {  4, 0, 64, 18,  2, 32,  0,  0 },
            {  4, 1, 80, 20,  1, 80,  0,  0 },
            {  4, 2, 36, 16,  4,  9,  0,  0 },
            {  4, 3, 48, 26,  2, 24,  0,  0 },

            {  5, 0,  86, 24,  2, 43,  0,  0 },
            {  5, 1, 108, 26,  1,108,  0,  0 },
            {  5, 2,  46, 22,  2, 11,  2, 12 },
            {  5, 3,  62, 18,  2, 15,  2, 16 },

            {  6, 0, 108, 16,  4, 27,  0,  0 },
            {  6, 1, 136, 18,  2, 68,  0,  0 },
            {  6, 2,  60, 28,  4, 15,  0,  0 },
            {  6, 3,  76, 24,  4, 19,  0,  0 },

            {  7, 0, 124, 18,  4, 31,  0,  0 },
            {  7, 1, 156, 20,  2, 78,  0,  0 },
            {  7, 2,  66, 26,  4, 13,  1, 14 },
            {  7, 3,  88, 18,  2, 14,  4, 15 },

            {  8, 0, 154, 22,  2, 38,  2, 39 },
            {  8, 1, 194, 24,  2, 97,  0,  0 },
            {  8, 2,  86, 26,  4, 14,  2, 15 },
            {  8, 3, 110, 22,  4, 18,  2, 19 },

            {  9, 0, 182, 22,  3, 36,  2, 37 },
            {  9, 1, 232, 30,  2,116,  0,  0 },
            {  9, 2, 100, 24,  4, 12,  4, 13 },
            {  9, 3, 132, 20,  4, 16,  4, 17 },

            { 10, 0, 216, 26,  4, 43,  1, 44 },
            { 10, 1, 274, 18,  2, 68,  2, 69 },
            { 10, 2, 122, 28,  6, 15,  2, 16 },
            { 10, 3, 154, 24,  6, 19,  2, 20 },

            // VERSION 11
            { 11, 0, 254, 30,  1, 50,  4, 51 },
            { 11, 1, 324, 20,  4, 81,  0,  0 },
            { 11, 2, 140, 24,  3, 12,  8, 13 },
            { 11, 3, 180, 28,  4, 22,  4, 23 },

            // VERSION 12
            { 12, 0, 290, 22,  6, 36,  2, 37 },
            { 12, 1, 370, 24,  2, 92,  2, 93 },
            { 12, 2, 158, 28,  7, 14,  4, 15 },
            { 12, 3, 206, 26,  4, 20,  6, 21 },

            // VERSION 13
            { 13, 0, 334, 22,  8, 37,  1, 38 },
            { 13, 1, 428, 26,  4,107,  0,  0 },
            { 13, 2, 180, 22, 12, 11,  4, 12 },
            { 13, 3, 244, 24,  8, 20,  4, 21 },

            // VERSION 14
            { 14, 0, 365, 24,  4, 40,  5, 41 },
            { 14, 1, 461, 30,  3,115,  1,116 },
            { 14, 2, 197, 24, 11, 12,  5, 13 },
            { 14, 3, 261, 20, 11, 16,  5, 17 },

            // VERSION 15
            { 15, 0, 415, 24,  5, 41,  5, 42 },
            { 15, 1, 523, 22,  5, 87,  1, 88 },
            { 15, 2, 223, 24, 11, 12,  7, 13 },
            { 15, 3, 295, 30,  5, 24,  7, 25 },

            // VERSION 16
            { 16, 0, 453, 28,  7, 45,  3, 46 },
            { 16, 1, 589, 24,  5, 98,  1, 99 },
            { 16, 2, 253, 30,  3, 15, 13, 16 },
            { 16, 3, 325, 24, 15, 19,  2, 20 },

            // VERSION 17
            { 17, 0, 507, 28, 10, 46,  1, 47 },
            { 17, 1, 647, 28,  1,107,  5,108 },
            { 17, 2, 283, 28,  2, 14, 17, 15 },
            { 17, 3, 367, 28,  1, 22, 15, 23 },

            // VERSION 18
            { 18, 0, 563, 26,  9, 43,  4, 44 },
            { 18, 1, 721, 30,  5,120,  1,121 },
            { 18, 2, 313, 28,  2, 14, 19, 15 },
            { 18, 3, 397, 28, 17, 22,  1, 23 },

            // VERSION 19
            { 19, 0, 627, 26,  3, 44, 11, 45 },
            { 19, 1, 795, 28,  3,113,  4,114 },
            { 19, 2, 341, 26,  9, 13, 16, 14 },
            { 19, 3, 445, 26, 17, 21,  4, 22 },

            // VERSION 20
            { 20, 0, 669, 26,  3, 41, 13, 42 },
            { 20, 1, 861, 28,  3,107,  5,108 },
            { 20, 2, 385, 28, 15, 15, 10, 16 },
            { 20, 3, 485, 30, 15, 24,  5, 25 },

            // VERSION 21
            { 21, 0, 714, 26, 17, 42,  0,  0 },
            { 21, 1, 932, 28,  4,116,  4,117 },
            { 21, 2, 406, 30, 19, 16,  6, 17 },
            { 21, 3, 512, 28, 17, 22,  6, 23 },

            // VERSION 22
            { 22, 0, 782, 28, 17, 46,  0,  0 },
            { 22, 1,1006, 28,  2,111,  7,112 },
            { 22, 2, 442, 24, 34, 13,  0,  0 },
            { 22, 3, 568, 30,  7, 24, 16, 25 },

            // VERSION 23
            { 23, 0, 860, 28,  4, 47, 14, 48 },
            { 23, 1,1094, 30,  4,121,  5,122 },
            { 23, 2, 464, 30, 16, 15, 14, 16 },
            { 23, 3, 614, 30, 11, 24, 14, 25 },

            // VERSION 24
            { 24, 0, 914, 28,  6, 45, 14, 46 },
            { 24, 1,1174, 30,  6,117,  4,118 },
            { 24, 2, 514, 30, 30, 16,  2, 17 },
            { 24, 3, 664, 30, 11, 24, 16, 25 },

            // VERSION 25
            { 25, 0,1000, 28,  8, 47, 13, 48 },
            { 25, 1,1276, 26,  8,106,  4,107 },
            { 25, 2, 538, 30, 22, 15, 13, 16 },
            { 25, 3, 718, 30,  7, 24, 22, 25 },

            // VERSION 26
            { 26, 0,1062, 28, 19, 46,  4, 47 },
            { 26, 1,1370, 28, 10,114,  2,115 },
            { 26, 2, 596, 30, 33, 16,  4, 17 },
            { 26, 3, 754, 28, 28, 22,  6, 23 },

            // VERSION 27
            { 27, 0,1128, 28, 22, 45,  3, 46 },
            { 27, 1,1468, 30,  8,122,  4,123 },
            { 27, 2, 628, 30, 12, 15, 28, 16 },
            { 27, 3, 808, 30,  8, 23, 26, 24 },

            // VERSION 28
            { 28, 0,1193, 28,  3, 45, 23, 46 },
            { 28, 1,1531, 30,  3,117, 10,118 },
            { 28, 2, 661, 30, 11, 15, 31, 16 },
            { 28, 3, 871, 30,  4, 24, 31, 25 },

            // VERSION 29
            { 29, 0,1267, 28, 21, 45,  7, 46 },
            { 29, 1,1631, 30,  7,116,  7,117 },
            { 29, 2, 701, 30, 19, 15, 26, 16 },
            { 29, 3, 911, 30,  1, 23, 37, 24 },

            // VERSION 30
            { 30, 0,1373, 28, 19, 47, 10, 48 },
            { 30, 1,1735, 30,  5,115, 10,116 },
            { 30, 2, 745, 30, 23, 15, 25, 16 },
            { 30, 3, 985, 30, 15, 24, 25, 25 },

            // VERSION 31
            { 31, 0,1455, 28,  2, 46, 29, 47 },
            { 31, 1,1843, 30, 13,115,  3,116 },
            { 31, 2, 793, 30, 23, 15, 28, 16 },
            { 31, 3,1033, 30, 42, 24,  1, 25 },

            // VERSION 32
            { 32, 0,1541, 28, 10, 46, 23, 47 },
            { 32, 1,1955, 30, 17,115,  0,  0 },
            { 32, 2, 845, 30, 19, 15, 35, 16 },
            { 32, 3,1115, 30, 10, 24, 35, 25 },

            // VERSION 33
            { 33, 0,1631, 28, 14, 46, 21, 47 },
            { 33, 1,2071, 30, 17,115,  1,116 },
            { 33, 2, 901, 30, 11, 15, 46, 16 },
            { 33, 3,1171, 30, 29, 24, 19, 25 },

            // VERSION 34
            { 34, 0,1725, 28, 14, 46, 23, 47 },
            { 34, 1,2191, 30, 13,115,  6,116 },
            { 34, 2, 961, 30, 59, 16,  1, 17 },
            { 34, 3,1231, 30, 44, 24,  7, 25 },

            // VERSION 35
            { 35, 0,1812, 28, 12, 47, 26, 48 },
            { 35, 1,2306, 30, 12,121,  7,122 },
            { 35, 2, 986, 30, 22, 15, 41, 16 },
            { 35, 3,1286, 30, 39, 24, 14, 25 },

            // VERSION 36
            { 36, 0,1914, 28,  6, 47, 34, 48 },
            { 36, 1,2434, 30,  6,121, 14,122 },
            { 36, 2,1054, 30,  2, 15, 64, 16 },
            { 36, 3,1354, 30, 46, 24, 10, 25 },

            // VERSION 37
            { 37, 0,1992, 28, 29, 46, 14, 47 },
            { 37, 1,2566, 30, 17,122,  4,123 },
            { 37, 2,1096, 30, 24, 15, 46, 16 },
            { 37, 3,1426, 30, 49, 24, 10, 25 },

            // VERSION 38
            { 38, 0,2102, 28, 13, 46, 32, 47 },
            { 38, 1,2702, 30,  4,122, 18,123 },
            { 38, 2,1142, 30, 42, 15, 32, 16 },
            { 38, 3,1502, 30, 48, 24, 14, 25 },

            // VERSION 39
            { 39, 0,2216, 28, 40, 47,  7, 48 },
            { 39, 1,2812, 30, 20,117,  4,118 },
            { 39, 2,1222, 30, 10, 15, 67, 16 },
            { 39, 3,1582, 30, 43, 24, 22, 25 },

            // VERSION 40
            { 40, 0,2334, 28, 18, 47, 31, 48 },
            { 40, 1,2956, 30, 19,118,  6,119 },
            { 40, 2,1276, 30, 20, 15, 61, 16 },
            { 40, 3,1666, 30, 34, 24, 34, 25 }
        };
        /// <summary>
        /// maximum char capacities byte [version, <see cref="ErrorCorrection"/> , <see cref="CodeMode"/> ]
        /// </summary>
        static readonly ushort[,,] CharacterCapacities = new ushort[40, 4, 4]
        {
            // Versione 1
            {
                { 34, 20, 14, 8 },    // M
                { 41, 25, 17, 10 },   // L
                { 17, 10, 7, 4 },     // H
                { 27, 16, 11, 7 }     // Q
            },

            // Versione 2
            {
                { 63, 38, 26, 16 },
                { 77, 47, 32, 20 },
                { 34, 20, 14, 8 },
                { 48, 29, 20, 12 }
            },

            // Versione 3
            {
                { 101, 61, 42, 26 },
                { 127, 77, 53, 32 },
                { 58, 35, 24, 15 },
                { 77, 47, 32, 20 }
            },

            // Versione 4
            {
                { 149, 90, 62, 38 },
                { 187, 114, 78, 48 },
                { 82, 50, 34, 21 },
                { 111, 67, 46, 28 }
            },

            // Versione 5
            {
                { 202, 122, 84, 52 },
                { 255, 154, 106, 65 },
                { 106, 64, 44, 27 },
                { 144, 87, 60, 37 }
            },

            // Versione 6
            {
                { 255, 154, 106, 65 },
                { 322, 195, 134, 82 },
                { 139, 84, 58, 36 },
                { 178, 108, 74, 45 }
            },

            // Versione 7
            {
                { 293, 178, 122, 75 },
                { 370, 224, 154, 95 },
                { 154, 93, 64, 39 },
                { 207, 125, 86, 53 }
            },

            // Versione 8
            {
                { 365, 221, 152, 93 },
                { 461, 279, 192, 118 },
                { 202, 122, 84, 52 },
                { 259, 157, 108, 66 }
            },

            // Versione 9
            {
                { 432, 262, 180, 111 },
                { 552, 335, 230, 141 },
                { 235, 143, 98, 60 },
                { 312, 189, 130, 80 }
            },

            // Versione 10
            {
                { 513, 311, 213, 131 },
                { 652, 395, 271, 167 },
                { 288, 174, 119, 74 },
                { 364, 221, 151, 93 }
            },

            // Versione 11
            {
                { 604, 366, 251, 155 },
                { 772, 468, 321, 198 },
                { 331, 200, 137, 85 },
                { 427, 259, 177, 109 }
            },

            // Versione 12
            {
                { 691, 419, 287, 177 },
                { 883, 535, 367, 226 },
                { 374, 227, 155, 96 },
                { 489, 296, 203, 125 }
            },

            // Versione 13
            {
                { 796, 483, 331, 204 },
                { 1022, 619, 425, 262 },
                { 427, 259, 177, 109 },
                { 580, 352, 241, 149 }
            },

            // Versione 14
            {
                { 871, 528, 362, 223 },
                { 1101, 667, 458, 282 },
                { 468, 283, 194, 120 },
                { 621, 376, 258, 159 }
            },

            // Versione 15
            {
                { 991, 600, 412, 254 },
                { 1250, 758, 520, 320 },
                { 530, 321, 220, 136 },
                { 703, 426, 292, 180 }
            },

            // Versione 16
            {
                { 1082, 656, 450, 277 },
                { 1408, 854, 586, 361 },
                { 602, 365, 250, 154 },
                { 775, 470, 322, 198 }
            },

            // Versione 17
            {
                { 1212, 734, 504, 310 },
                { 1548, 938, 644, 397 },
                { 674, 408, 280, 173 },
                { 876, 531, 364, 224 }
            },

            // Versione 18
            {
                { 1346, 816, 560, 345 },
                { 1725, 1046, 718, 442 },
                { 746, 452, 310, 191 },
                { 948, 574, 394, 243 }
            },

            // Versione 19
            {
                { 1500, 909, 624, 384 },
                { 1903, 1153, 792, 488 },
                { 813, 493, 338, 208 },
                { 1063, 644, 442, 272 }
            },

            // Versione 20
            {
                { 1600, 970, 666, 410 },
                { 2061, 1249, 858, 528 },
                { 919, 557, 382, 235 },
                { 1159, 702, 482, 297 }
            },

            // Versione 21
            {
                { 1708, 1035, 711, 438 },
                { 2232, 1352, 929, 572 },
                { 969, 587, 403, 248 },
                { 1224, 742, 509, 314 }
            },

            // Versione 22
            {
                { 1872, 1134, 779, 480 },
                { 2409, 1460, 1003, 618 },
                { 1056, 640, 439, 270 },
                { 1358, 823, 565, 348 }
            },

            // Versione 23
            {
                { 2059, 1248, 857, 528 },
                { 2620, 1588, 1091, 672 },
                { 1108, 672, 461, 284 },
                { 1468, 890, 611, 376 }
            },

            // Versione 24
            {
                { 2188, 1326, 911, 561 },
                { 2812, 1704, 1171, 721 },
                { 1228, 744, 511, 315 },
                { 1588, 963, 661, 407 }
            },

            // Versione 25
            {
                { 2395, 1451, 997, 614 },
                { 3057, 1853, 1273, 784 },
                { 1286, 779, 535, 330 },
                { 1718, 1041, 715, 440 }
            },

            // Versione 26
            {
                { 2544, 1542, 1059, 652 },
                { 3283, 1990, 1367, 842 },
                { 1425, 864, 593, 365 },
                { 1804, 1094, 751, 462 }
            },

            // Versione 27
            {
                { 2701, 1637, 1125, 692 },
                { 3517, 2132, 1465, 902 },
                { 1501, 910, 625, 385 },
                { 1933, 1172, 805, 496 }
            },

            // Versione 28
            {
                { 2857, 1732, 1190, 732 },
                { 3669, 2223, 1528, 940 },
                { 1581, 958, 658, 405 },
                { 2085, 1263, 868, 534 }
            },

            // Versione 29
            {
                { 3035, 1839, 1264, 778 },
                { 3909, 2369, 1628, 1002 },
                { 1677, 1016, 698, 430 },
                { 2181, 1322, 908, 559 }
            },

            // Versione 30
            {
                { 3289, 1994, 1370, 843 },
                { 4158, 2520, 1732, 1066 },
                { 1782, 1080, 742, 457 },
                { 2358, 1429, 982, 604 }
            },

            // Versione 31
            {
                { 3486, 2113, 1452, 894 },
                { 4417, 2677, 1840, 1132 },
                { 1897, 1150, 790, 486 },
                { 2473, 1499, 1030, 634 }
            },

            // Versione 32
            {
                { 3693, 2238, 1538, 947 },
                { 4686, 2840, 1952, 1201 },
                { 2022, 1226, 842, 518 },
                { 2670, 1618, 1112, 684 }
            },

            // Versione 33
            {
                { 3909, 2369, 1628, 1002 },
                { 4965, 3009, 2068, 1273 },
                { 2157, 1307, 898, 553 },
                { 2805, 1700, 1168, 719 }
            },

            // Versione 34
            {
                { 4134, 2506, 1722, 1060 },
                { 5253, 3183, 2188, 1347 },
                { 2301, 1394, 958, 590 },
                { 2949, 1787, 1228, 756 }
            },

            // Versione 35
            {
                { 4343, 2632, 1809, 1113 },
                { 5529, 3351, 2303, 1417 },
                { 2361, 1431, 983, 605 },
                { 3081, 1867, 1283, 790 }
            },

            // Versione 36
            {
                { 4588, 2780, 1911, 1176 },
                { 5836, 3537, 2431, 1496 },
                { 2524, 1530, 1051, 647 },
                { 3244, 1966, 1351, 832 }
            },

            // Versione 37
            {
                { 4775, 2894, 1989, 1224 },
                { 6153, 3729, 2563, 1577 },
                { 2625, 1591, 1093, 673 },
                { 3417, 2071, 1423, 876 }
            },

            // Versione 38
            {
                { 5039, 3054, 2099, 1292 },
                { 6479, 3927, 2699, 1661 },
                { 2735, 1658, 1139, 701 },
                { 3599, 2181, 1499, 923 }
            },

            // Versione 39
            {
                { 5313, 3220, 2213, 1362 },
                { 6743, 4087, 2809, 1729 },
                { 2927, 1774, 1219, 750 },
                { 3791, 2298, 1579, 972 }
            },

            // Versione 40
            {
                { 5596, 3391, 2331, 1435 },
                { 7089, 4296, 2953, 1817 },
                { 3057, 1852, 1273, 784 },
                { 3993, 2420, 1663, 1024 }
            }
        };
        /// <summary>
        /// [<see cref="CodeMode"/> ]
        /// </summary>
        static readonly ushort[] MaxCharCountAt40L = new ushort[] { 7089, 4296, 2953, 1817 };
        /// <summary>
        /// 4 bit [<see cref="CodeMode"/> ]
        /// </summary>
        static readonly byte[] CodeModeBits = new byte[] { 1, 2, 4, 8, 7 };

        /// <summary>
        /// bits used for count indicator = [MaxVersion, Numeric, Alphanumeric, Byte, Kanji]
        /// </summary>
        static readonly byte[,] CharCountIndicator = new byte[,]
        { 
            { 9, 10, 9, 8, 8 }, 
            { 26, 12, 11, 16, 10 }, 
            { 40, 14, 13, 16, 12 }
        };
        #endregion


        public bool this[int i, int j]
        {
            get => matrix[i, j];
        }

        /// <summary>
        /// </summary>
        /// <remarks>encode in ISO/IEC 8859-1 </remarks>
        public QRCode(string text, ErrorCorrection errorlevel = ErrorCorrection.M, MaskPattern maskpattern = MaskPattern.Four)
        {
            var str = Encoding.UTF8.GetBytes(text);

            CodeModeLevel = GetSmallerCodeMode(text);
            ErrorCorrectionLevel = errorlevel;
            MaskPatternLevel = maskpattern;
            Version = GetMinVersion(str.Length, CodeModeLevel, errorlevel);

            Init(Version);


            int byteSize = ErrorCorrectionCode[(Version - 1) * 4 + (int)errorlevel, 2];
            int bitsSize = byteSize * 8;
            BitArray encoded = new BitArray(byteSize * 8);
            
            int pos = 0;
            Encode(encoded, ref pos, str);

            Debug.WriteLine(encoded.ToExtendedRowString(pos));
        }


        void Init(int version)
        {
            if (version == 0) throw new ArgumentException("version 0 is invalid");

            Version = version;
            Dim = GetDimension(version);

            matrix = new QRMatrix(Dim);

            DrawFinderPattern(0, 0);
            DrawFinderPattern(0, Dim - 7);
            DrawFinderPattern(Dim - 7, 0);
            DrawWhiteSeparators();
            DrawTimingPatterns();
            DrawDarkModule();
            DrawAlignmentPatterns();
            
            //15bit
            int fis = GetFormatInformationString(ErrorCorrectionLevel, MaskPatternLevel) & 0x7FFF;
            DrawFormatString(fis);

            if (version >= 7)
            {
                //18bit
                int vis = VersionInformationStrings[version - 1] & 0x3FFFF;
                DrawVersionStrings(vis);
            }
        }



        /// <summary>
        /// <see cref="CodeMode.Kanji"/> and greater not implemented
        /// </summary>
        public static CodeMode GetSmallerCodeMode(string text)
        {
            //text.All(Char.IsDigit);
            if (text.All(c => c >= '0' && c <= '9'))
                return CodeMode.Numeric;

            if (text.All(c => Alphanumeric.Contains(c)))
                return CodeMode.Alphanumeric;

            return CodeMode.Byte;
        }

        /// <summary>
        /// determine which is the smallest version [1-40] that can contain that number of characters
        /// for the encoding mode and desired error correction level.
        /// </summary>
        /// <returns>return 0 for error</returns>
        public static int GetMinVersion(int count, CodeMode mode, ErrorCorrection error = ErrorCorrection.M)
        {
            if (count > MaxCharCountAt40L[(byte)mode]) return 0;

            int version = 0;
            while (count > CharacterCapacities[version++, (int)error, (int)mode] && version < 40) ;

            return version;
        }


        /// <summary>
        /// </summary>
        /// <param name="offset">position in stream</param>
        /// <param name="data">bytes to write</param>
        /// <param name="count">bits of data to write</param>
        void WriteToStream(BitArray stream, int offset, int data, int count)
        {
            int shift = 1 << (count - 1);
            for (int i = 0; i < count; i++, shift >>= 1)
                stream[i + offset] = (data & shift) > 0;
        }


        /// <summary>
        /// </summary>
        /// <param name="pos">update position in buffer</param>
        void Encode(BitArray encoded, ref int pos, byte[] data)
        {
            //add 4bit mode indicator
            int modeindicator = CodeModeBits[(int)CodeModeLevel];
            WriteToStream(encoded, pos, modeindicator, 4); pos += 4;

            //get requested bits character count indicator (8-16bits)
            int i = 0;
            while (CharCountIndicator[i, 0] < Version) i++;
            int bits = CharCountIndicator[i, (int)CodeModeLevel + 1];
            WriteToStream(encoded, pos, data.Length, bits); pos += bits;

            switch (CodeModeLevel)
            {
                case CodeMode.Numeric: EncodeNumeric(encoded, ref pos, data); break;
                case CodeMode.Alphanumeric: EncodeAlphanumeric(encoded, ref pos, data); break;
            }
            //pos now is size of encoded 
            int missing = 8 - (pos % 8);
            while (missing > 0) { encoded[pos++] = false; missing--; }

            //missing bytes add 236 - 17 untill end
            bool flag = true;
            while (pos < encoded.Count)
            {
                WriteToStream(encoded, pos, flag ? 236 : 17, 8); pos += 8;
                flag = !flag;
            }


        }

        int getDigit(byte c)
        {
            if (c < '0' || c > '9') throw new Exception("error getting char code as digit");
            return c - '0';
        }

        int getFromAlphabet(byte c)
        {
            int code = Array.IndexOf(Alphanumeric, (char)c);
            if (code < 0) throw new Exception("error getting char code");
            return code;
        }

        /// <summary>
        ///  1. For each pair of characters, get the number representation then multiply the first by 45 and add the second, then convert to 11-bit.<br/>
        ///  2. If you are encoding an odd number of characters, final character convert it into a 6-bit.
        /// </summary>
        void EncodeAlphanumeric(BitArray encoded, ref int pos, byte[] data)
        {
            int i, a = 0;
            int pair = data.Length - data.Length % 2;

            for (i = 0; i < pair;)
            {
                //11bit 0x7FF
                a = getFromAlphabet(data[i++]);
                a = a * 45 + getFromAlphabet(data[i++]);
                //a &= 0x7FF;
                WriteToStream(encoded, pos, a, 11); pos += 11;
            }
            if (data.Length > pair)
            {
                a = getFromAlphabet(data[i++]);
                WriteToStream(encoded, pos, a, 6); pos += 6;
            }

        }

        /// <summary>
        ///  1. split the string into groups of three digits. (the final group of digits will have to be only one or two numbers long.) <br/>
        ///  2. treat each group of digits as a three digit number and convert into 10 binary bits.<br/>
        ///  3. if a group starts with a zero, interpreted as a two-digit number and convert it to 7 binary bits.<br/>
        ///  4. if a group starts with two zero, interpreted as a one-digit number and convert it to 4 binary bits.<br/>
        /// </summary>
        void EncodeNumeric(BitArray encoded, ref int pos, byte[] data)
        {

            int bits = 0; //10bit 0x3FF

            for (int i=0; i < data.Length; i++)
            {
                int b = getDigit(data[i]);
                bits = (bits * 10 + b);
                if ((i+1)% 3 == 0)
                {
                    bits &= 0x3FF;
                    bits = 0;
                }

            }

        }



        #region static functions
        /// <summary>
        /// </summary>
        /// <param name="errorLevel">2 bit</param>
        /// <param name="maskPattern">3 bit</param>
        byte GetFiveBitFormat(ErrorCorrection errorLevel, MaskPattern maskPattern) => (byte)(((byte)errorLevel & 3) << 3 | ((byte)maskPattern & 7));
        int GetFormatInformationString(ErrorCorrection errorLevel, MaskPattern maskPattern)
        {
            ushort Polynomial_FS = 0b_10100110111;
            ushort Polynomial_MS = 0b_101010000010010;
            string name = errorLevel.ToString() + ((int)maskPattern).ToString();

            int fivebit = GetFiveBitFormat(ErrorCorrection.L, MaskPattern.Four) & 0x1F;


            /*
            //11000000000000
            int paddedfivebit = fivebit << 10;
            //10100110111000 
            int polynomial = Polynomial_FS << 3;
            //0001 1001 1011 1000
            int first = fivebit ^ polynomial;
            */
            return FormatInformationStrings[fivebit] & 0x7FFF;
        }
        int GetDimension(int version) => 21 + (version - 1) * 4;
        void DrawRow(byte bits, int count, int ioffset, int joffset)
        {
            for (int k = count - 1; k >= 0; k--)
                matrix[ioffset, joffset + count - 1 - k] = (bits & (1 << k)) > 0;
            ioffset++;
        }
        void DrawFinderPattern(int ioffset, int joffset)
        {
            for (int i = 0; i < 7; i++)
                for (int j = 0; j < 7; j++)
                    matrix.MarkUsed(i + ioffset, j + joffset);

            //for (int k = 0; k < 7; k++)
            //    this[i, j + k] = this[i + 6, j + k] = this[i + k, j] = this[i + k, j + 6] = true;

            DrawRow(0b_1111111, 7, ioffset++, joffset);
            DrawRow(0b_1000001, 7, ioffset++, joffset);
            DrawRow(0b_1011101, 7, ioffset++, joffset);
            DrawRow(0b_1011101, 7, ioffset++, joffset);
            DrawRow(0b_1011101, 7, ioffset++, joffset);
            DrawRow(0b_1000001, 7, ioffset++, joffset);
            DrawRow(0b_1111111, 7, ioffset++, joffset);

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
                    DrawAlignmentPattern(ci - 2, cj - 2);
                }
        }
        void DrawAlignmentPattern(int ioffset, int joffset)
        {
            for (int i = 0; i < 5; i++)
                for (int j = 0; j < 5; j++)
                    matrix.MarkUsed(i + ioffset, j + joffset);

            DrawRow(0b_11111, 5, ioffset++, joffset);
            DrawRow(0b_10001, 5, ioffset++, joffset);
            DrawRow(0b_10101, 5, ioffset++, joffset);
            DrawRow(0b_10001, 5, ioffset++, joffset);
            DrawRow(0b_11111, 5, ioffset++, joffset);

            //for (int k = 0; k < 5; k++)
            //    this[ci + k, cj] = this[ci + k, cj + 4] =
            //    this[ci, cj + k] = this[ci + 4, cj + k] = true;

        }
        /// <summary>
        /// </summary>
        void DrawWhiteSeparators()
        {
            for (int k = 0; k < 8; k++)
            {
                matrix.MarkUsed(k, 7);
                matrix.MarkUsed(7, k);
                matrix.MarkUsed(Dim - 8 + k, 7);
                matrix.MarkUsed(7, Dim - 8 + k);
                matrix.MarkUsed(k, Dim - 8);
                matrix.MarkUsed(Dim - 8, k);
            }
        }
        void DrawTimingPatterns()
        {
            bool bit = true;
            for (int k = 8; k < Dim - 8; k++, bit = !bit)
            {
                matrix.MarkUsed(6, k);
                matrix.MarkUsed(k, 6);
                matrix[6, k] = matrix[k, 6] = bit;
            }
        }
        void DrawDarkModule()
        {
            matrix[Dim - 8, 8] = true;
            matrix.MarkUsed(Dim - 8, 8);
        }
        /// <summary>
        /// draw 15bit Format Information String
        /// </summary>
        void DrawFormatString(int fis)
        {
            int k = 0;
            bool consume(int m) => (fis & (1 << m)) > 0;

            matrix[0, 8] = matrix[8, Dim - 1] = consume(k++);
            matrix[1, 8] = matrix[8, Dim - 2] = consume(k++);
            matrix[2, 8] = matrix[8, Dim - 3] = consume(k++);
            matrix[3, 8] = matrix[8, Dim - 4] = consume(k++);
            matrix[4, 8] = matrix[8, Dim - 5] = consume(k++);
            matrix[5, 8] = matrix[8, Dim - 6] = consume(k++);
            matrix[7, 8] = matrix[8, Dim - 7] = consume(k++);
            matrix[8, 8] = matrix[8, Dim - 8] = consume(k++);
            matrix[8, 7] = matrix[Dim - 7, 8] = consume(k++);
            matrix[8, 5] = matrix[Dim - 6, 8] = consume(k++);
            matrix[8, 4] = matrix[Dim - 5, 8] = consume(k++);
            matrix[8, 3] = matrix[Dim - 4, 8] = consume(k++);
            matrix[8, 2] = matrix[Dim - 3, 8] = consume(k++);
            matrix[8, 1] = matrix[Dim - 2, 8] = consume(k++);
            matrix[8, 0] = matrix[Dim - 1, 8] = consume(k++);

            matrix.MarkUsed(8, 8);
            for (k = 0; k < 8; k++)
            {
                matrix.MarkUsed(8, k);
                matrix.MarkUsed(k, 8);
                matrix.MarkUsed(8, Dim - 8 + k);
                matrix.MarkUsed(Dim - 8 + k, 8);
            }
        }
        /// <summary>
        /// draw 18bit Version Information String only for version &gt;= 7
        /// </summary>
        void DrawVersionStrings(int vis)
        {
            for (int i = 0; i < 18; i++)
            {
                int x = i % 3 + Dim - 11;
                int y = i / 3;
                matrix[x, y] = matrix[y, x] = (vis & (1 << i)) > 0;
                matrix.MarkUsed(x, y);
                matrix.MarkUsed(y, x);
            }
        }
        void DrawMaskPattern(int pattern)
        {
            for (int i = 0; i < Dim; i++)
                for (int j = 0; j < Dim; j++)
                    matrix[i, j] = MaskPatterns[pattern](i, j);
        }
        #endregion
    }
}

using Common;
using Common.Tools;
using System;
using System.Collections.Generic;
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
        public QRMatrix matrix { get; private set; }
        public CodeMode CodeModeLevel { get; private set; } = CodeMode.Byte;
        public MaskPattern MaskPatternLevel { get; private set; } = MaskPattern.Four;
        public ErrorCorrection ErrorCorrectionLevel { get; private set; } = ErrorCorrection.M;
        public int Dim { get; private set; } = 0;
        public int Version { get; private set; } = 0;
        
        #region Constants
        public const int MinVersion = 1;
        public const int MaxVersion = 40;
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
            var encoded = Encoding.UTF8.GetBytes(text);
            
            CodeModeLevel = GetSmallerCodeMode(text);
            ErrorCorrectionLevel = errorlevel;
            MaskPatternLevel = maskpattern;
            Version = GetMinVersion(encoded.Length, CodeModeLevel, errorlevel);

            Init(Version);


            int bits = 0;
            if (Version <= 9) bits = CharCountIndicator[0, (int)CodeModeLevel];
            if (Version <= 26) bits = CharCountIndicator[1, (int)CodeModeLevel];
            if (Version <= 40) bits = CharCountIndicator[2, (int)CodeModeLevel];

            long data = encoded.Length | (CodeModeBits[(int)CodeModeLevel] << bits);


            switch (CodeModeLevel)
            {
                case CodeMode.Alphanumeric: EncodeAlphanumeric(encoded); break;
            }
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
        void EncodeAlphanumeric(byte[] encoded)
        {
            int bits = 0; //11bit 0x7FF

            for (int i = 0; i < encoded.Length; i++)
            {
                int a = getFromAlphabet(encoded[i]);
                bits = (bits * 45 + a);
                if ((i + 1) % 2 == 0)
                {
                    bits &= 0x7FF;
                    bits = 0;
                }
            }

        }

        /// <summary>
        ///  1. split the string into groups of three digits. (the final group of digits will have to be only one or two numbers long.) <br/>
        ///  2. treat each group of digits as a three digit number and convert into 10 binary bits.<br/>
        ///  3. if a group starts with a zero, interpreted as a two-digit number and convert it to 7 binary bits.<br/>
        ///  4. if a group starts with two zero, interpreted as a one-digit number and convert it to 4 binary bits.<br/>
        /// </summary>
        void EncodeNumeric(byte[] encoded)
        {

            int bits = 0; //10bit 0x3FF

            for (int i=0; i < encoded.Length; i++)
            {
                int b = getDigit(encoded[i]);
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

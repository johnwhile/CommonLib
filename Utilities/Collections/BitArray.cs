using Common.Maths;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using static System.Windows.Forms.AxHost;

namespace Common.Tools
{

    /// <summary>
    /// One dimensinal bit array
    /// <code>
    /// ─────► i (W)<br/>
    /// </code>
    /// </summary>
    public class BitArray : IEnumerable<bool>
    {
        const int FULL = unchecked((int)0xffffffff);
        protected int count;
        protected TBuffer<int> stream;

        /// <summary>
        /// Empty constructor
        /// </summary>
        private BitArray() : base()
        {

        }

        /// <summary>
        /// </summary>
        public BitArray(int count)
        {
            this.count = count;
            //length = (count + 32 - 1) / 32;
            int size = (count - 1) / 32 + 1;
            if (size < 1 || size > int.MaxValue) throw new ArgumentOutOfRangeException("wrong Size");
            //stream = new int[size];
            stream = new TBuffer<int>(size);
        }

        /// <summary>
        /// Initialize a field using a bitfield, if the stream.lenght &lt; size * 8 the remain bits will be set to 0
        /// </summary>
        public BitArray(byte[] data) : this(data.Length * 8)
        {
            stream.SetGeneric(data, 0, sizeof(byte));
            //MemoryTool.WriteStruct(data, stream, data.Length);
        }
        public BitArray(IEnumerable<int> data, int offset, int count)
        {
            throw new NotImplementedException();
            List<int> ints = new List<int>(data);

            int i = 0;
            foreach (int d in data)
            {
                if (i>offset)
                {

                }
                i++;
            }
        }


        /// <summary>
        /// The size of bit's field, can be any number but BytesSize was always a multiple of 4 bytes
        /// </summary>
        public int Count
        {
            get => count;
        }

        public int GetZeroCount => Count - GetOneCount;
        
        /// <summary>
        /// Count numbers of bit 1. It's a calculation, not a simple returned value
        /// </summary>
        public int GetOneCount
        {
            get
            {
                int count = 0;
                int mask = 1;
                foreach (int chunk in stream)
                {
                    mask = 1;
                    switch (chunk)
                    {
                        case FULL: count += 32; break;
                        case 0: break;
                        default: for (int i = 0; i < 32; i++, mask <<= 1) if ((chunk & mask) != 0) count++; break;
                    }
                }
                return count;
            }
        }

        /// <summary>
        /// return true for '1' or false for '0'
        /// </summary>
        public bool this[int i]
        {
            get => getbit(i / 32, i % 32);
            set 
            {
                if (value) stream[i / 32] |= 1 << (i % 32);
                else stream[i / 32] &= ~(1 << (i % 32));
            }
        }

        bool getbit(int ichuck, int ioffset) => (stream[ichuck] & (1 << ioffset)) != 0;

        public void SetAll(bool value)
        {
            int n = value ? FULL : 0;
            for (int i = 0; i < stream.Count; i++) stream[i] = n;
        }

        /// <summary>
        /// Do AND operator for all bits
        /// </summary>
        public void AND(BitArray data)
        {
            int min = Math.Min(stream.Count, data.stream.Count);
            for (int i = 0; i < min; i++) stream[i] = stream[i] & data.stream[i];
        }
        /// <summary>
        /// Do OR operator for all bits
        /// </summary>
        public void OR(BitArray data)
        {
            int min = Math.Min(stream.Count, data.stream.Count);
            for (int i = 0; i < min; i++) stream[i] = stream[i] | data.stream[i];
        }
        /// <summary>
        /// Do NOT operator for all bits
        /// </summary>
        public void NOT()
        {
            for (int i = 0; i < stream.Count; i++) stream[i] = ~stream[i];
        }



        /// <summary>
        /// Find in the integer's chunk the "value" from "ioffset"
        /// </summary>
        protected int search(int ichunk, int ioffset, bool value)
        {
            while (ioffset < 32 && getbit(ichunk, ioffset) != value) { ioffset++; }
            return ioffset >= 32 ? -1 : ioffset + ichunk * 32;
        }
        /// <summary>
        /// Find in the field the "value" from "istart".
        /// Code optimized
        /// </summary>
        public virtual int Search(int istart, bool value)
        {
            // the integer's block containing the istart's index
            int ichunkStart = istart / 32;
            // the bits offset of integer's bits
            int ioffset = istart % 32;
            // the index of integer's array
            int ichunk = ichunkStart;
            // the all '1' bits after ioffset
            int maskR, empty;

            if (value)
            {
                // the all '1' bits after ioffset
                maskR = FULL << ioffset;
                empty = 0;
            }
            else
            {
                maskR = FULL << (ioffset);
                empty = FULL;
            }

            //string test0 = Tool.GetBinaryString((uint)field[ichunk]);
            //string test2 = Tool.GetBinaryString((uint)maskR);


            //--------------------------------------
            // test the list from "start" to "end"
            //--------------------------------------


            // beginning integer contain a '1' after offset (valid for case '1' or '0')
            int chunkInteger = value ? stream[ichunk] : ~stream[ichunk];

            //string test = Tool.GetBinaryString((uint)(chunkInteger & maskR));

            if ((chunkInteger & maskR) != 0)
            {
                return search(ichunk, ioffset, value);
            }
            ichunk++;

            // filter 32 by 32 indices the list for a fast search
            while (ichunk < stream.Count && stream[ichunk] == empty) { ichunk++; }

            //--------------------------------------
            // if not found test from "0" to "start"
            //--------------------------------------
            if (ichunk >= stream.Count)
            {
                // filter 32 by 32 indices the list for a fast search
                ichunk = 0;
                while (ichunk < ichunkStart && stream[ichunk] == empty) { ichunk++; }

                if (ichunk >= ichunkStart)
                {
                    // begining integer contain a '1' before offset
                    chunkInteger = value ? stream[ichunk] : ~stream[ichunk];
                    if ((chunkInteger & (~maskR)) != 0)
                        return search(ichunk, 0, value);
                }
                else
                {
                    return search(ichunk, 0, value);
                }
                //--------------------------------------
                // if all chunk block are empty return not-found
                //--------------------------------------
                return -1;
            }
            else
            {
                return search(ichunk, 0, value);
            }
        }
        /// <summary>
        /// Find in the field the "value" from "istart".
        /// code use the standard access function
        /// </summary>
        protected int search_old(int istart, bool value)
        {
            int i = istart;
            // first test the list from "istart" to "end"
            while (i < count && this[i] != value) { i++; }

            // if not found test from "0" to "istart"
            if (i >= count)
            {
                i = 0;
                while (i < istart && this[i] != value) { i++; }
                if (i >= istart) return -1;
            }

            return i;
        }

        /// <summary>
        /// Convert bitarray in string with '1' or '0'
        /// </summary>
        /// <param name="compactmode">the 3dstudio maxscript bitarray is the best way to rappresent a random sequence</param>
        protected string getbitstring(int Start, int Size, bool compactmode)
        {
            int End = Start + Size;

            // convert to a string like 3dstudio maxscript bitarray : {1...3,5} where show only true values
            if (compactmode)
            {
                StringBuilder str = new StringBuilder();

                int istart = Start;
                int iend = Start;
                bool firstgroup = true;
                str.Append('{');

                do
                {
                    // jump to next value '1'
                    // remark : the first boolean test is necessary to exit if you reach the last value
                    while (istart < End && !this[istart]) istart++;
                    iend = istart + 1;

                    // jump to next value '0'
                    while (iend < End && this[iend]) iend++;

                    if (istart < End)
                    {
                        if (istart > Start && !firstgroup)
                            str.Append(',');

                        if (istart + 1 < iend)
                            str.Append(string.Format("{0}..{1}", istart - Start, iend - Start - 1));
                        else
                            str.Append(string.Format("{0}", istart - Start));

                        istart = iend;
                        firstgroup = false;
                    }
                    else
                    {
                        break;
                    }
                }
                while (iend < End);

                str.Append('}');

                return str.ToString();
            }
            // write bitsxbits
            else
            {
                char[] chars = new char[Size];
                for (int i = 0; i < Size; i++) chars[i] = this[Start + i] ? '■' : '□';
                return new string(chars);
            }
        }

        public virtual string ToExtendedRowString(int? Counter)
        {
            int counter = Counter.HasValue ? Math.Min(Counter.Value, Count) : Count;

            StringBuilder str = new StringBuilder();
            char[] chars = new char[17];
            int j = 0;
            int i = 0;

            while (i < counter)
            {
                chars[j++] = this[i++] ? '1' : '0';
                if (j == 8) chars[j++] = '_';
                if (j > 16)
                {
                    str.AppendLine(new string(chars));
                    j = 0;
                }
            }
            if (j > 0)
            {
                while (j < 17) chars[j++] = '.';
                str.AppendLine(new string(chars));
            }

            return str.ToString();
        }

        /// <summary>
        /// Convert bitarray in string with '1' or '0'
        /// </summary>
        public virtual string ToExtendedString() => getbitstring(0, count, false);
        /// <summary>
        /// Convert bitarray in string with '1' or '0' (compact mode)
        /// </summary>
        public virtual string ToCompactString() => getbitstring(0, count, true);


        public static T Clone<T>(T source) where T : BitArray
        {
            T copy = (T)Activator.CreateInstance(typeof(T), true);
            //copy.stream = (int[])source.stream.Clone();
            copy.count = source.count;
            return copy;
        }

        #region Enumerators
        public IEnumerator<bool> GetEnumerator()
        {
            int i, j;
            int size = stream.Count;
            for (i = 0; i < size; i++)
            {
                int remain = i < size - 1 ? 32 : count % 32;
                int value = stream[i];
                for (j = 0; j < remain; j++)
                    yield return (value & (1 << j)) != 0;
            }
            yield break;
        }

        IEnumerator IEnumerable.GetEnumerator()=> GetEnumerator();
        
        /// <summary>
        /// yield return implementation, return all bit from 0 to last
        /// </summary>
        public IEnumerable<bool> BooleanList
        {
            get
            {
                int i = 0;
                int size = stream.Count;
                // from 0 to last full-used chunk
                while (i < size - 1)
                {
                    int chunk = stream[i];

                    if (chunk == FULL) for (int j = 0; j < 32; j++) yield return true;
                    else if (chunk == 0) for (int j = 0; j < 32; j++) yield return false;
                    else for (int  j = 0, mask = 1; j < 32; j++, mask <<= 1) yield return (stream[i] & mask) != 0;

                    i++;
                }
                // last chunk can not be completly used
                if (i < size)
                {
                    int chunk = stream[i];
                    int remain = count % 32;
                    for (int j = 0, mask = 1; j < remain; j++, mask <<= 1) yield return (stream[i] & mask) != 0;
                }
                yield break;
            }
        }
        /// <summary>
        /// inverted list of <see cref="IndicesList"/>
        /// </summary>
        public IEnumerable<int> IndicesListInverted
        {
            get
            {
                int size = stream.Count;
                int i = size - 1;

                // last chunk can not be completly used
                int chunk = stream[i];
                int remain = count % 32;
                for (int j = remain, mask = 1 << remain-1; j >= 0; j--, mask >>= 1)
                    if ((chunk & mask) != 0) yield return i * 32 + j;
                i--;

                // from last full-used chunk to 0
                while (i >= 0)
                {
                    chunk = stream[i];

                    if (chunk == FULL)
                        for (int j = 31; j >= 0; j--) yield return i * 32 + j;
                    else if (chunk != 0)
                        for (int j  = 31, mask = 1 << 31; j >= 0; j--, mask >>= 1)
                            if ((chunk & mask) != 0) yield return i * 32 + j;
                    i--;
                }
            }
        }
        /// <summary>
        /// yield return implementation, return the bit value as position index, from begin to end
        /// </summary>
        public IEnumerable<int> IndicesList
        {
            get
            {
                int i = 0;
                int size = stream.Count;
                // from 0 to last full-used chunk
                while (i < size - 1)
                {
                    int chunk = stream[i];

                    // if chunk is full return all number
                    if (chunk == FULL)
                        for (int j = 0; j < 32; j++) yield return i * 32 + j;
                    // if chunk is not empty and not full, calculate each bit
                    else if (chunk != 0)
                        for (int j = 0, mask = 1; j < 32; j++, mask <<= 1)
                            if ((chunk & mask) != 0) yield return i * 32 + j;
                    // if chunk is empty move to next
                    i++;
                }

                // last chunk can not be completly used
                if (i < size)
                {
                    int chunk = stream[i];
                    int remain = count % 32;
                    for (int j = 0, mask = 1; j < remain; j++, mask <<= 1)
                        if ((chunk & mask) != 0) yield return i * 32 + j;
                }
                yield break;
            }
        }
        #endregion
    }
    /// <summary>
    /// Two dimension Bit array <br/>
    /// <code>
    /// ┌─────► j (W)<br/>
    /// │<br/>
    /// │<br/>
    /// ▼<br/>
    /// i(H)<br/></code>
    /// </summary>
    public class BitArray2 : BitArray
    {
        int width, height;
        public int Height { get { return height; } }
        public int Width { get { return width; } }

        /// <summary>
        /// </summary>
        /// <param name="width">colums</param>
        /// <param name="heigth">rows</param>
        public BitArray2(int width, int heigth)
            : base(width * heigth)
        {
            this.width = width;
            this.height = heigth;
        }


        /// <summary>
        /// </summary>
        /// <param name="i">Row [0-Height]</param>
        /// <param name="j">Column [0-Width]</param>
        public bool this[int i, int j]
        {
            get => base[i * width + j];
            set => base[i * width + j] = value;
        }

        /// <summary>
        /// Convert a bitmap to a 2d grid of bit, set '1' when Brightness of pixel less than threshold
        /// </summary>
        public static BitArray2 FromBitmap(Bitmap map, float threshold = 0.5f)
        {
            BitArray2 densitymap = new BitArray2(map.Width, map.Height);

            int w = map.Width;
            int h = map.Height;

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color p = map.GetPixel(x, h - y - 1);

                    //Console.WriteLine(string.Format("get {0} {1} {2}", x, y,p));

                    if (p.GetBrightness() < threshold)
                    {
                        //Console.WriteLine(string.Format("Set {0} {1}",x,y));
                        densitymap[x, y] = true;
                    }
                }
            return densitymap;
        }
        /// <summary>
        /// Convert a bitmap to a 2d grid of bit, set '1' when Brightness of pixel less than threshold
        /// </summary>
        public Bitmap ToBitmap()
        {
            Bitmap bmp = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);

            for (int i = 0; i < height; i++)
                for (int j = 0; j < width; j++)
                    bmp.SetPixel(i, j, this[i, j] ? Color.Black : Color.White);
                
            return bmp;
        }


        /// <summary>
        /// Remember that the output is a table with first value the coord[0,0] so match graficaly to a bitmap
        /// coordinates, not cartesian
        /// </summary>
        public override string ToExtendedString()
        {
            StringBuilder str = new StringBuilder();
            for (int i = 0; i < height; i++)
                str.AppendLine(base.getbitstring(i * width, width, false));
            return str.ToString();
        }
        public override string ToCompactString()
        {
            StringBuilder str = new StringBuilder();
            for (int i = 0; i < height; i++)
                str.AppendLine(i + "." + base.getbitstring(i * width, width, true));
            return str.ToString();
        }

    }

    /// <summary>
    /// Three dimension Bit array <br/>
    /// <code>
    /// <br/>
    ///   k (D)
    ///  /
    /// ┌─────► j (W)<br/>
    /// │<br/>
    /// │<br/>
    /// ▼<br/>
    /// i(H)<br/></code>
    /// </summary>
    public class BitStream3 : BitArray
    {
        int width, heigth, depth;
        public int Height => heigth;
        public int Width => width;
        public int Depth => depth;

        /// <summary>
        /// </summary>
        /// <param name="width">colums</param>
        /// <param name="heigth">rows</param>
        public BitStream3(int width, int heigth, int depth)
            : base(width * heigth * depth)
        {
            this.width = width;
            this.heigth = heigth;
            this.depth = depth;
        }

        /// <summary>
        /// </summary>
        /// <param name="i">Row [0-Height]</param>
        /// <param name="j">Column [0-Width]</param>
        public bool this[Vector3ui coord]
        {
            get => base[(int)(coord.x * width + coord.y * heigth + coord.z)];
            set => base[(int)(coord.x * width + coord.y * heigth + coord.z)] = value;
        }
        /// <summary>
        /// </summary>
        /// <param name="i">Row [0-Height]</param>
        /// <param name="j">Column [0-Width]</param>
        public bool this[int i, int j, int k]
        {
            get => base[i * width + j * heigth + k];
            set => base[i * width + j * heigth + k] = value;
        }
    }

}

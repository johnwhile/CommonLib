using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Common;

namespace Test_Code
{
    public class EncodeStructArray<OUT,IN>
        where OUT :unmanaged
        where IN : unmanaged
    {
        public readonly StructBuffer<IN> buffer;
        public readonly Func<IN, OUT> Decoder;
        public readonly Func<OUT, IN> Encoder;

        /// <summary>
        /// 
        /// </summary>
        /// <param name="Capacity">number of <typeparamref name="IN"/> items</param>
        public EncodeStructArray(Func<IN,OUT> Decoder, Func<OUT,IN> Encoder, int Capacity =0)
        {
            this.Decoder = Decoder;
            this.Encoder = Encoder;
            buffer = new StructBuffer<IN>(Capacity);
        }

        public OUT this[int i]
        {
            get { return Decoder(buffer[i]); }
            set { buffer[i] = Encoder(value); }
        }

    }
}

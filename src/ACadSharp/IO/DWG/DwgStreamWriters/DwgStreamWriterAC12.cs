using ACadSharp.IO.DWG.DwgStreamWriters;
using System.IO;
using System.Text;

namespace ACadSharp.IO.DWG
{
	internal class DwgStreamWriterAC12 : DwgStreamWriterBase
	{
		public DwgStreamWriterAC12(Stream stream, Encoding encoding) : base(stream, encoding)
		{
		}

		/// <summary>
		/// Before AutoCAD 2007 (R13 – 2004, the writers derived from this one) a text that is not empty ends with a zero byte
		/// that the length counts; an empty text is only its zero length. AutoCAD writes them so in R14, 2000 and 2004.
		/// </summary>
		public override void WriteVariableText(string value)
		{
			if (string.IsNullOrEmpty(value))
			{
				this.WriteBitShort(0);
				return;
			}

			byte[] bytes = this.Encoding.GetBytes(value);
			this.WriteBitShort((short)(bytes.Length + 1));
			this.WriteBytes(bytes);
			this.WriteByte(0);
		}
	}
}

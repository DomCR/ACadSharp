using ACadSharp.IO.DWG.DwgStreamReaders;
using CSUtilities.Converters;
using System.IO;
using System.Text;

namespace ACadSharp.IO.DWG
{
	internal class DwgStreamReaderAC21 : DwgStreamReaderAC18
	{
		public DwgStreamReaderAC21(Stream stream, bool resetPosition) : base(stream, resetPosition) { }
		
		public override string ReadTextUnicode()
		{
			// XData and XRecord strings carry an explicit UTF-16 code-unit count.
			// Preserve embedded or trailing NULs that are part of the original payload.
			int textLength = this.ReadShort<LittleEndianConverter>();
			return textLength == 0 ? string.Empty : this.ReadString(textLength * 2, Encoding.Unicode);
		}
	
		public override string ReadVariableText()
		{
			int textLength = this.ReadBitShort();
			string value;
			if (textLength == 0)
			{
				value = string.Empty;
			}
			else
			{
				//Correct the text length by shifting 1 bit
				short length = (short)(textLength << 1);
				//Read the string and get rid of the empty bytes
				value = this.ReadString(length, Encoding.Unicode).Replace("\0", "");
			}
			return value;
		}
	}
}

using ACadSharp.IO.DWG;
using ACadSharp.IO.DWG.DwgStreamReaders;
using CSUtilities.Converters;
using System.IO;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.Internal;

public class DwgStreamReaderTests
{
	[Theory]
	[InlineData(ACadVersion.AC1015, 30, 1252, "café", false)]
	[InlineData(ACadVersion.AC1018, 30, 1252, "café", true)]
	[InlineData(ACadVersion.AC1015, 40, 949, "한글", false)]
	[InlineData(ACadVersion.AC1018, 40, 949, "한글", true)]
	public void ReadTextUnicodeCodePageIndexTest(ACadVersion version, byte codePageIndex, int codePage, string text, bool nullTerminated)
	{
#if !NET48
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#endif
		byte[] bytes = Encoding.GetEncoding(codePage).GetBytes(nullTerminated ? text + "\0" : text);

		MemoryStream stream = new MemoryStream();
		stream.Write(LittleEndianConverter.Instance.GetBytes((short)bytes.Length), 0, 2);
		stream.WriteByte(codePageIndex);
		stream.Write(bytes, 0, bytes.Length);

		IDwgStreamReader reader = DwgStreamReaderBase.GetStreamHandler(version, stream, resetPositon: true);

		Assert.Equal(text, reader.ReadTextUnicode());
	}
}

using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.XData;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.Tables;

public class TextStyleTests
{
	[Fact]
	public void ClonePreservesFontDataFromDxf()
	{
		string path = Path.Combine(TestVariables.SamplesFolder, "sample_AC1032_ascii.dxf");
		CadDocument source = DxfReader.Read(path);
		TextStyle original = source.TextStyles["custom_text_style"];
		TextStyle clone = (TextStyle)original.Clone();
		clone.Name = "cloned_style";
		source.TextStyles.Add(clone);

		using MemoryStream output = new MemoryStream();
		DxfWriter.Write(output, source);
		using MemoryStream input = new MemoryStream(output.ToArray());
		TextStyle reopened = DxfReader.Read(input).TextStyles[clone.Name];

		Assert.Equal(original.Filename, reopened.Filename);
		Assert.True(reopened.ExtendedData.TryGet(AppId.DefaultName, out ExtendedData data));
		Assert.Equal("Consolas", Assert.IsType<ExtendedDataString>(data.Records[0]).Value);
		Assert.Equal(49, Assert.IsType<ExtendedDataInteger32>(data.Records[1]).Value);
	}

	[Fact]
	public void CloneKeepsFontRecordsIndependent()
	{
		TextStyle style = new TextStyle("source");
		ExtendedData fontData = new ExtendedData(new ExtendedDataRecord[]
		{
			new ExtendedDataString("Consolas"),
			new ExtendedDataInteger32(49),
			new ExtendedDataBinaryChunk(new byte[] { 1, 2, 3 })
		});
		style.ExtendedData.Add(AppId.DefaultName, fontData);
		style.ExtendedData.Add("OTHER_APP");

		TextStyle clone = (TextStyle)style.Clone();
		Assert.True(clone.ExtendedData.TryGet(AppId.DefaultName, out ExtendedData clonedData));
		Assert.False(clone.ExtendedData.ContainsKeyName("OTHER_APP"));
		Assert.IsType<ExtendedDataString>(clonedData.Records[0]).Value = "Arial";
		Assert.IsType<ExtendedDataInteger32>(clonedData.Records[1]).Value = 34;
		Assert.IsType<ExtendedDataBinaryChunk>(clonedData.Records[2]).Value[0] = 9;
		clonedData.Records.Clear();

		Assert.Equal("Consolas", Assert.IsType<ExtendedDataString>(fontData.Records[0]).Value);
		Assert.Equal(49, Assert.IsType<ExtendedDataInteger32>(fontData.Records[1]).Value);
		Assert.Equal(new byte[] { 1, 2, 3 }, Assert.IsType<ExtendedDataBinaryChunk>(fontData.Records[2]).Value);

		Line line = new Line();
		line.ExtendedData.Add(AppId.DefaultName, fontData);
		Assert.Empty(line.Clone().ExtendedData);
	}
}

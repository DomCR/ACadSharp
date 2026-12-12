using ACadSharp.IO;
using System;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgEditingTimeTests
{
	public static TheoryData<string> Versions { get; } = new()
	{
		"AC1015", "AC1018", "AC1021", "AC1024", "AC1027", "AC1032",
	};

	[Theory]
	[MemberData(nameof(Versions))]
	public void DwgAndDxfOfTheSameDrawingReadTheSameEditingTime(string version)
	{
		CadDocument dwg = DwgReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg"));
		CadDocument dxf = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}_ascii.dxf"));

		Assert.True(Math.Abs((dwg.Header.TotalEditingTime - dxf.Header.TotalEditingTime).TotalSeconds) < 1,
			$"DWG {dwg.Header.TotalEditingTime}, DXF {dxf.Header.TotalEditingTime}");
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1032)]
	public void EditingTimeSurvivesDwgRoundtrip(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		TimeSpan time = new TimeSpan(1, 9, 39, 27, 250);
		doc.Header.TotalEditingTime = time;

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadDocument read = DwgReader.Read(new MemoryStream(stream.ToArray()));

		Assert.Equal(time, read.Header.TotalEditingTime);
	}
}

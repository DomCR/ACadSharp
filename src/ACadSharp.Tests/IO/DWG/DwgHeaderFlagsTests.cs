using ACadSharp.Header;
using ACadSharp.IO;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgHeaderFlagsTests
{
	public static TheoryData<string> Versions { get; } = new()
	{
		"AC1015", "AC1018", "AC1021", "AC1024", "AC1027", "AC1032",
	};

	private static object[] flags(CadHeader h)
	{
		return new object[]
		{
			h.CurrentEntityLineWeight, h.EndCaps, h.JoinStyle, h.DisplayLineWeight,
			h.XEdit, h.ExtendedNames, h.PlotStyleMode, h.LoadOLEObject,
		};
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void DwgAndDxfOfTheSameDrawingReadTheSameFlags(string version)
	{
		CadHeader dwg = DwgReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg")).Header;
		CadHeader dxf = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}_ascii.dxf")).Header;

		Assert.Equal(flags(dxf), flags(dwg));
	}

	[Theory]
	[InlineData(LineWeightType.ByLayer, 0, 0, true, true, false)]
	[InlineData(LineWeightType.ByBlock, 1, 2, false, true, true)]
	[InlineData(LineWeightType.W35, 2, 1, true, false, true)]
	[InlineData(LineWeightType.Default, 3, 3, false, false, false)]
	public void FlagsSurviveDwgRoundtrip(LineWeightType lineWeight, short endCaps, short joinStyle, bool display, bool xedit, bool ole)
	{
		CadDocument doc = new CadDocument(ACadVersion.AC1018);
		CadHeader h = doc.Header;
		h.CurrentEntityLineWeight = lineWeight;
		h.EndCaps = endCaps;
		h.JoinStyle = joinStyle;
		h.DisplayLineWeight = display;
		h.XEdit = xedit;
		h.LoadOLEObject = ole;

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadHeader read = DwgReader.Read(new MemoryStream(stream.ToArray())).Header;

		Assert.Equal(flags(h), flags(read));
	}
}

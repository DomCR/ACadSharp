using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Types.Units;
using CSMath;
using System.IO;
using Xunit;

namespace ACadSharp.Tests.Entities;

public class DimensionArcFormattingTests
{
	[Fact]
	public void GetMeasurementTextFormatsArcLengthAsLinearDistance()
	{
		CadDocument doc = new CadDocument(ACadVersion.AC1032);
		DimensionStyle style = new DimensionStyle("arc-length")
		{
			LinearScaleFactor = 2,
			LinearUnitFormat = LinearUnitFormat.Decimal,
			DecimalPlaces = 2,
			DecimalSeparator = '.'
		};
		DimensionArc dimension = new DimensionArc
		{
			Center = XYZ.Zero,
			FirstPoint = new XYZ(10, 0, 0),
			SecondPoint = new XYZ(0, 10, 0),
			DefinitionPoint = new XYZ(7, 7, 0),
			Style = style
		};
		doc.Entities.Add(dimension);

		Assert.Equal("31.42", dimension.GetMeasurementText());

		using MemoryStream dxf = new MemoryStream();
		DxfWriter.Write(dxf, doc);
		using MemoryStream dxfInput = new MemoryStream(dxf.ToArray());
		Assert.Equal("31.42", DxfReader.Read(dxfInput).GetCadObject<DimensionArc>(dimension.Handle).GetMeasurementText());

		using MemoryStream dwg = new MemoryStream();
		DwgWriter.Write(dwg, doc);
		using MemoryStream dwgInput = new MemoryStream(dwg.ToArray());
		Assert.Equal("31.42", DwgReader.Read(dwgInput).GetCadObject<DimensionArc>(dimension.Handle).GetMeasurementText());
	}
}

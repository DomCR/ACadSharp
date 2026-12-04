using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.XData;
using CSMath;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DXF;

public class DxfWriterSingleObjectTests : WriterSingleObjectTests
{
	public DxfWriterSingleObjectTests(ITestOutputHelper output) : base(output) { }

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1015(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1015);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1018(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1018);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1021(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1021);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1024(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1024);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1027(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1027);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1032(SingleCaseGenerator data)
	{
		this.writeDxfFile(data, ACadVersion.AC1032);
	}

	[Theory]
	[InlineData(-90, 270, -90, 270)]
	[InlineData(180, 540, -180, 180)]
	[InlineData(-540, -180, -180, 180)]
	[InlineData(540, 180, 180, -180)]
	[InlineData(-180, -540, 180, -180)]
	[InlineData(0, 360, 0, 360)]
	[InlineData(0, -360, 0, -360)]
	[InlineData(360, 720, 0, 360)]
	[InlineData(90, 90, 90, 90)]
	[InlineData(0, 90, 0, 90)]
	[InlineData(450, 540, 90, 180)]
	[InlineData(-540, -450, -180, -90)]
	public void WriteHatchNormalizesBoundaryAngles(double startDegrees, double endDegrees, double expectedStartDegrees, double expectedEndDegrees)
	{
		double startAngle = MathHelper.DegToRad(startDegrees);
		double endAngle = MathHelper.DegToRad(endDegrees);
		double expectedStartAngle = MathHelper.DegToRad(expectedStartDegrees);
		double expectedEndAngle = MathHelper.DegToRad(expectedEndDegrees);

		SingleCaseGenerator data = new SingleCaseGenerator();
		data.CreateHatchFullSweeps();

		Hatch hatch = Assert.Single(data.Document.Entities.OfType<Hatch>());
		Hatch.BoundaryPath.Arc arc = Assert.Single(
			hatch.Paths.SelectMany(p => p.Edges).OfType<Hatch.BoundaryPath.Arc>());
		Hatch.BoundaryPath.Ellipse ellipse = Assert.Single(
			hatch.Paths.SelectMany(p => p.Edges).OfType<Hatch.BoundaryPath.Ellipse>());
		arc.StartAngle = ellipse.StartAngle = startAngle;
		arc.EndAngle = ellipse.EndAngle = endAngle;
		ellipse.CounterClockWise = false;

		using MemoryStream output = new MemoryStream();
		DxfWriter.Write(output, data.Document);

		using MemoryStream input = new MemoryStream(output.ToArray());
		CadDocument result = DxfReader.Read(input);
		Hatch writtenHatch = Assert.Single(result.Entities.OfType<Hatch>());
		arc = Assert.Single(writtenHatch.Paths.SelectMany(p => p.Edges).OfType<Hatch.BoundaryPath.Arc>());
		ellipse = Assert.Single(writtenHatch.Paths.SelectMany(p => p.Edges).OfType<Hatch.BoundaryPath.Ellipse>());

		Assert.Equal(expectedStartAngle, arc.StartAngle, 12);
		Assert.Equal(expectedEndAngle, arc.EndAngle, 12);
		Assert.Equal(expectedStartAngle, ellipse.StartAngle, 12);
		Assert.Equal(expectedEndAngle, ellipse.EndAngle, 12);
		Assert.InRange(arc.StartAngle, -MathHelper.TwoPI, MathHelper.TwoPI);
		Assert.InRange(arc.EndAngle, -MathHelper.TwoPI, MathHelper.TwoPI);
		Assert.InRange(ellipse.StartAngle, -MathHelper.TwoPI, MathHelper.TwoPI);
		Assert.InRange(ellipse.EndAngle, -MathHelper.TwoPI, MathHelper.TwoPI);
		Assert.True(arc.CounterClockWise);
		Assert.False(ellipse.CounterClockWise);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void WriteSeqendPreservesItsXData(bool binary)
	{
		const string appName = "SEQEND_TEST";
		CadDocument document = new CadDocument(ACadVersion.AC1032);
		Polyline2D polyline = new Polyline2D(new[] { new Vertex2D(XYZ.Zero), new Vertex2D(XYZ.AxisX) }, false);
		document.Entities.Add(polyline);
		polyline.Vertices.Seqend.ExtendedData.Add(appName, new ExtendedData(new[] { new ExtendedDataString("seqend") }));

		using MemoryStream output = new MemoryStream();
		DxfWriter.Write(output, document, binary);

		using MemoryStream input = new MemoryStream(output.ToArray());
		Polyline2D written = Assert.Single(DxfReader.Read(input).Entities.OfType<Polyline2D>());
		Assert.Empty(written.ExtendedData);
		Assert.All(written.Vertices, vertex => Assert.Empty(vertex.ExtendedData));
		Assert.True(written.Vertices.Seqend.ExtendedData.TryGet(appName, out ExtendedData data));
		Assert.Equal("seqend", Assert.IsType<ExtendedDataString>(Assert.Single(data.Records)).Value);
	}

	protected virtual void writeDxfFile(SingleCaseGenerator data, ACadVersion version)
	{
		Assert.True(data.HasExecuted, $"The writer has failed during it's execution.");

		string path = this.getPath(data.Name, "dxf", version);
		data.Document.Header.Version = version;

		if (TestVariables.SaveOutputInStream)
		{
			MemoryStream ms = new MemoryStream();
			DxfWriter.Write(ms, data.Document, false, notification: this.onNotification);
			data.Stream = new MemoryStream(ms.ToArray());
		}
		else
		{
			DxfWriter.Write(path, data.Document, false, notification: this.onNotification);
		}

		if (TestVariables.SelfCheckOutput)
		{
			this._output.WriteLine("--- starting read ---");

			DxfReaderConfiguration readConfiguration = new DxfReaderConfiguration()
			{
				IgnoreProxyGraphics = false
			};

			CadDocument doc = null;
			if (TestVariables.SaveOutputInStream)
			{
				doc = DxfReader.Read(data.Stream, readConfiguration, this.onNotification);
			}
			else
			{
				doc = DxfReader.Read(path, readConfiguration, this.onNotification);
			}

			data.Format = CadFileFormat.DXF;
			data.AssertRoundtrip?.Invoke(doc);
		}
	}
}

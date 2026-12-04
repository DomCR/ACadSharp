using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

public class DwgWriterSingleObjectTests : WriterSingleObjectTests
{
	public DwgWriterSingleObjectTests(ITestOutputHelper output) : base(output) { }

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1015(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1015);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1018(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1018);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1021(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1021);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1024(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1024);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1027(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1027);
	}

	[Theory()]
	[MemberData(nameof(Data))]
	public void WriteCasesAC1032(SingleCaseGenerator data)
	{
		this.writeDwgFile(data, ACadVersion.AC1032);
	}

	[Theory]
	[InlineData(ACadVersion.AC1018, 0, 0)]
	[InlineData(ACadVersion.AC1024, 17, 214)]
	[InlineData(ACadVersion.AC1032, 17, 214)]
	public void WriteLwPolylinePreservesSupportedVertexIds(ACadVersion version, int firstId, int lastId)
	{
		CadDocument document = new CadDocument(version);
		LwPolyline polyline = new LwPolyline();
		polyline.Vertices.Add(new LwPolyline.Vertex { Location = XY.Zero, Id = 17, Bulge = 0.5 });
		polyline.Vertices.Add(new LwPolyline.Vertex { Location = new XY(10, 0), StartWidth = 2, EndWidth = 3 });
		polyline.Vertices.Add(new LwPolyline.Vertex { Location = new XY(10, 5), Id = 214 });
		document.Entities.Add(polyline);

		using MemoryStream output = new MemoryStream();
		DwgWriter.Write(output, document);

		using MemoryStream input = new MemoryStream(output.ToArray());
		LwPolyline written = Assert.Single(DwgReader.Read(input).Entities.OfType<LwPolyline>());
		Assert.Equal(new[] { firstId, 0, lastId }, written.Vertices.Select(vertex => vertex.Id));
		Assert.Equal(0.5, written.Vertices[0].Bulge);
		Assert.Equal(2, written.Vertices[1].StartWidth);
		Assert.Equal(3, written.Vertices[1].EndWidth);
	}

	protected virtual void writeDwgFile(SingleCaseGenerator data, ACadVersion version)
	{
		Assert.True(data.HasExecuted, $"The writer has failed during it's execution.");

		string path = this.getPath(data.Name, "dwg", version);
		data.Document.Header.Version = version;

		DwgWriterConfiguration configuration = new DwgWriterConfiguration()
		{
			WriteXRecords = true,
		};

		if (TestVariables.SaveOutputInStream)
		{
			MemoryStream ms = new MemoryStream();
			DwgWriter.Write(ms, data.Document, configuration, notification: this.onNotification);
			data.Stream = new MemoryStream(ms.ToArray());
		}
		else
		{
			DwgWriter.Write(path, data.Document, configuration, this.onNotification);
		}

		if (TestVariables.SelfCheckOutput)
		{
			this._output.WriteLine("--- starting read ---");

			DwgReaderConfiguration readConfiguration = new DwgReaderConfiguration()
			{
				IgnoreProxyGraphics = false
			};

			CadDocument doc = null;
			if (TestVariables.SaveOutputInStream)
			{
				doc = DwgReader.Read(data.Stream, readConfiguration, this.onNotification);
			}
			else
			{
				doc = DwgReader.Read(path, readConfiguration, this.onNotification);
			}

			data.Format = CadFileFormat.DWG;
			data.AssertRoundtrip?.Invoke(doc);
		}
	}
}
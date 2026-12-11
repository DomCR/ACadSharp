using ACadSharp.Entities;
using ACadSharp.Exceptions;
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.IO.DWG;
using ACadSharp.IO.DWG.DwgStreamReaders;
using ACadSharp.Objects;
using ACadSharp.Tests.Common;
using System.IO;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

public class DwgWriterTests : IOTestsBase
{
	public DwgWriterTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void WriteEmptyTest(ACadVersion version)
	{
		string path = Path.Combine(TestVariables.OutputSamplesFolder, $"out_empty_sample_{version}.dwg");
		CadDocument doc = new CadDocument();
		doc.Header.Version = version;

		using (var wr = new DwgWriter(path, doc))
		{
			if (this.isSupportedVersion(version))
			{
				wr.Write();
			}
			else
			{
				Assert.Throws<CadNotSupportedException>(() => wr.Write());
				return;
			}
		}

		using (var re = new DwgReader(path, this.onNotification))
		{
			CadDocument readed = re.Read();
		}
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void WriteHeaderTest(ACadVersion version)
	{
		CadDocument doc = new CadDocument();
		doc.Header.Version = version;

		MemoryStream stream = new MemoryStream();

		using (var wr = new DwgWriter(stream, doc))
		{
			if (this.isSupportedVersion(version))
			{
				wr.Write();
			}
			else
			{
				Assert.Throws<CadNotSupportedException>(() => wr.Write());
				return;
			}
		}

		stream = new MemoryStream(stream.ToArray());

		using (var re = new DwgReader(stream, this.onNotification))
		{
			CadHeader header = re.ReadHeader();
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1015, false)]
	[InlineData(ACadVersion.AC1015, true)]
	[InlineData(ACadVersion.AC1032, false)]
	[InlineData(ACadVersion.AC1032, true)]
	public void WriteHeaderPointsToPlotSettingsDictionary(ACadVersion version, bool hasPlotSettings)
	{
		CadDocument document = new CadDocument(version);
		ulong expectedHandle = 0;
		if (hasPlotSettings)
		{
			CadDictionary dictionary = document.RootDictionary.GetEntry<CadDictionary>(CadDictionary.AcadPlotSettings);
			dictionary.Add(new PlotSettings("OriginProbe"));
			expectedHandle = dictionary.Handle;
		}
		else
		{
			Assert.True(document.RootDictionary.Remove(CadDictionary.AcadPlotSettings));
		}

		using MemoryStream stream = new MemoryStream();
		new DwgHeaderWriter(stream, document, Encoding.ASCII).Write();
		stream.Position = 0;
		var streamReader = DwgStreamReaderBase.GetStreamHandler(version, stream, Encoding.ASCII);
		DwgHeaderReader reader = new DwgHeaderReader(version, streamReader, new CadHeader());
		reader.Read(0, out DwgHeaderHandlesCollection handles);

		Assert.Equal(expectedHandle, handles.DICTIONARY_PLOTSETTINGS);
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void WritePreview(ACadVersion version)
	{
		if (!TestVariables.SavePreview)
		{
			return;
		}

		string image = Path.Combine(TestVariables.SamplesFolder, $"preview.png");
		string path = Path.Combine(TestVariables.OutputSamplesFolder, $"prview_{version}.dwg");
		CadDocument doc = new CadDocument();
		doc.Header.Version = version;

		using (var wr = new DwgWriter(path, doc))
		{
			if (this.isSupportedVersion(version))
			{
				wr.Preview = new DwgPreview(DwgPreview.PreviewType.Png, new byte[80], File.ReadAllBytes(image));
				wr.Write();
			}
			else
			{
				Assert.Throws<CadNotSupportedException>(() => wr.Write());
				return;
			}
		}

		using (var re = new DwgReader(path, this.onNotification))
		{
			CadDocument readed = re.Read();
		}
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void WriteSummaryTest(ACadVersion version)
	{
		if (version <= ACadVersion.AC1015)
			return;

		CadDocument doc = new CadDocument();
		doc.Header.Version = version;
		doc.SummaryInfo = new CadSummaryInfo
		{
			Title = "This is a random title",
			Subject = "This is a subject",
			Author = "ACadSharp",
			Keywords = "My Keyworks",
			Comments = "This is my comment"
		};

		MemoryStream stream = new MemoryStream();

		using (var wr = new DwgWriter(stream, doc))
		{
			if (this.isSupportedVersion(version))
			{
				wr.Write();
			}
			else
			{
				Assert.Throws<CadNotSupportedException>(() => wr.Write());
				return;
			}
		}

		stream = new MemoryStream(stream.ToArray());

		using (var re = new DwgReader(stream, this.onNotification))
		{
			CadSummaryInfo info = re.ReadSummaryInfo();

			Assert.Equal(doc.SummaryInfo.Title, info.Title);
			Assert.Equal(doc.SummaryInfo.Subject, info.Subject);
			Assert.Equal(doc.SummaryInfo.Author, info.Author);
			Assert.Equal(doc.SummaryInfo.Keywords, info.Keywords);
			Assert.Equal(doc.SummaryInfo.Comments, info.Comments);
		}
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void WriteTest(ACadVersion version)
	{
		CadDocument doc = new CadDocument();
		doc.Header.Version = version;

		this.addEntities(doc);

		string path = Path.Combine(TestVariables.OutputSamplesFolder, $"out_sample_{version}.dwg");

		using (var wr = new DwgWriter(path, doc))
		{
			wr.OnNotification += this.onNotification;
			if (this.isSupportedVersion(version))
			{
				wr.Write();
			}
			else
			{
				Assert.Throws<CadNotSupportedException>(() => wr.Write());
				return;
			}
		}

		using (var re = new DwgReader(path, this.onNotification))
		{
			CadDocument readed = re.Read();
		}
	}

	private void addEntities(CadDocument doc)
	{
		doc.Entities.Add(EntityFactory.Create<Point>());
		doc.Entities.Add(EntityFactory.Create<Line>());
	}
}
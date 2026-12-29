using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tests.TestModels;
using System.Collections.Generic;
using System.IO;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DXF;

public class DxfReaderTests : CadReaderTestsBase<DxfReader>
{
	public DxfReaderTests(ITestOutputHelper output) : base(output)
	{
		this._docIntegrity.IsDxf = true;
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertBlockRecords(FileModel test)
	{
		base.AssertBlockRecords(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertDocumentContent(FileModel test)
	{
		base.AssertDocumentContent(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertDocumentDefaults(FileModel test)
	{
		base.AssertDocumentDefaults(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertDocumentHeader(FileModel test)
	{
		base.AssertDocumentHeader(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertDocumentTree(FileModel test)
	{
		base.AssertDocumentTree(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void AssertTableHierarchy(FileModel test)
	{
		base.AssertTableHierarchy(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public override void CheckPaperViewportsTest(FileModel test)
	{
		base.CheckPaperViewportsTest(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public void IsBinaryTest(FileModel test)
	{
		if (test.Path.Contains("ascii"))
		{
			Assert.False(DxfReader.IsBinary(test.Path));
		}
		else
		{
			Assert.True(DxfReader.IsBinary(test.Path));
		}

		using (DxfReader reader = new DxfReader(test.Path))
		{
			if (test.Path.Contains("ascii"))
			{
				Assert.False(reader.IsBinary());
			}
			else
			{
				Assert.True(reader.IsBinary());
			}
		}
	}

	[Theory]
	[InlineData("sample_AC1018_ascii.dxf")]
	[InlineData("sample_AC1018_binary.dxf")]
	public void PlotStyleDictionarySurvivesDwgRoundTrip(string fileName)
	{
		List<NotificationEventArgs> notifications = new List<NotificationEventArgs>();
		NotificationEventHandler collect = (_, e) => notifications.Add(e);

		CadDocument doc = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, fileName), collect);
		assertPlotStyleDictionary(doc, notifications);

		notifications.Clear();
		using MemoryStream output = new MemoryStream();
		DwgWriter.Write(output, doc, notification: collect);
		assertNoPlotStyleWarnings(doc, notifications);
		notifications.Clear();
		using MemoryStream input = new MemoryStream(output.ToArray());
		assertPlotStyleDictionary(DwgReader.Read(input, collect), notifications);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	public void ReadAsciiTest(FileModel test)
	{
		base.ReadTest(test);
	}

	[Theory]
	[MemberData(nameof(DxfBinaryFiles))]
	public void ReadBinaryTest(FileModel test)
	{
		base.ReadTest(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public void ReadEntities(FileModel test)
	{
		List<Entity> entities = null;
		using (DxfReader reader = new DxfReader(test.Path))
		{
			reader.OnNotification += this.onNotification;
			entities = reader.ReadEntities();
		}

		Assert.NotNull(entities);
		Assert.NotEmpty(entities);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	public void ReadHeaderAciiTest(FileModel test)
	{
		base.ReadHeaderTest(test);
	}

	[Theory]
	[MemberData(nameof(DxfBinaryFiles))]
	public void ReadHeaderBinaryTest(FileModel test)
	{
		base.ReadHeaderTest(test);
	}

	[Theory]
	[MemberData(nameof(DxfAsciiFiles))]
	[MemberData(nameof(DxfBinaryFiles))]
	public void ReadTables(FileModel test)
	{
		CadDocument doc = null;
		using (DxfReader reader = new DxfReader(test.Path))
		{
			reader.OnNotification += this.onNotification;
			doc = reader.ReadTables();
		}

		Assert.NotNull(doc);
		Assert.NotNull(doc.AppIds);
		Assert.NotNull(doc.BlockRecords);
		Assert.NotNull(doc.DimensionStyles);
		Assert.NotNull(doc.LineTypes);
		Assert.NotNull(doc.TextStyles);
		Assert.NotNull(doc.UCSs);
		Assert.NotNull(doc.Views);
		Assert.NotNull(doc.VPorts);
	}

	private static void assertPlotStyleDictionary(CadDocument doc, IEnumerable<NotificationEventArgs> notifications)
	{
		Assert.True(doc.RootDictionary.TryGetEntry(CadDictionary.AcadPlotStyleName, out CadDictionaryWithDefault styles));
		Assert.True(styles.TryGetEntry("Normal", out AcdbPlaceHolder normal));
		Assert.Same(normal, styles.DefaultEntry);
		assertNoPlotStyleWarnings(doc, notifications);
	}

	private static void assertNoPlotStyleWarnings(CadDocument doc, IEnumerable<NotificationEventArgs> notifications)
	{
		Assert.True(doc.RootDictionary.TryGetEntry(CadDictionary.AcadPlotStyleName, out CadDictionaryWithDefault styles));
		Assert.DoesNotContain(notifications, e =>
			(e.NotificationType == NotificationType.Warning || e.NotificationType == NotificationType.Error)
			&& (e.Message.Contains(CadDictionary.AcadPlotStyleName) || e.Message.EndsWith($"|{styles.Handle}")));
	}
}
using ACadSharp.Header;
using ACadSharp.IO;
using ACadSharp.Objects;
using ACadSharp.Tests.TestModels;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

/// <summary>
/// Objects of a type the library does not read are kept as the bytes they
/// were read with, and written back unchanged to a file of the same version.
/// </summary>
public class DwgRawObjectTests : IOTestsBase
{
	public DwgRawObjectTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(DwgFilePaths))]
	public void UnknownObjectsRoundTripTest(FileModel test)
	{
		DwgReaderConfiguration configuration = new DwgReaderConfiguration
		{
			KeepUnknownNonGraphicalObjects = true,
		};
		CadDocument doc = DwgReader.Read(test.Path, configuration, this.onNotification);
		ACadVersion version = doc.Header.Version;
		if (!this.isSupportedVersion(version) || version == ACadVersion.AC1014)
		{
			return;
		}

		List<UnknownNonGraphicalObject> kept = doc.GetCadObjects<UnknownNonGraphicalObject>()
			.Where(o => o.RawData != null)
			.ToList();
		Dictionary<ulong, byte[]> raw = kept.ToDictionary(o => o.Handle, o => o.RawData.GetData());
		//The data of each object starts with its class number, which must stay as read
		Dictionary<string, short> numbers = kept
			.GroupBy(o => o.DxfClass.DxfName)
			.ToDictionary(g => g.Key, g => g.First().DxfClass.ClassNumber);

		MemoryStream stream = new MemoryStream();
		using (DwgWriter writer = new DwgWriter(stream, doc))
		{
			writer.Write();
		}

		CadDocument copy = DwgReader.Read(new MemoryStream(stream.ToArray()), configuration, this.onNotification);

		Dictionary<ulong, byte[]> read = copy.GetCadObjects<UnknownNonGraphicalObject>()
			.Where(o => o.RawData != null)
			.ToDictionary(o => o.Handle, o => o.RawData.GetData());
		Assert.Equal(raw.Keys.OrderBy(h => h), read.Keys.OrderBy(h => h));
		foreach (KeyValuePair<ulong, byte[]> item in raw)
		{
			Assert.Equal(item.Value, read[item.Key]);
		}

		foreach (KeyValuePair<string, short> item in numbers)
		{
			Assert.Equal(item.Value, copy.Classes.First(c => c.DxfName == item.Key).ClassNumber);
		}
	}

	[Theory]
	[MemberData(nameof(DwgFilePaths))]
	public void UnknownObjectsNotWrittenToOtherVersionTest(FileModel test)
	{
		DwgReaderConfiguration configuration = new DwgReaderConfiguration
		{
			KeepUnknownNonGraphicalObjects = true,
		};
		CadDocument doc = DwgReader.Read(test.Path, configuration, this.onNotification);
		if (doc.Header.Version == ACadVersion.AC1018 || !this.isSupportedVersion(doc.Header.Version))
		{
			return;
		}

		doc.Header.Version = ACadVersion.AC1018;
		MemoryStream stream = new MemoryStream();
		using (DwgWriter writer = new DwgWriter(stream, doc))
		{
			writer.Write();
		}

		CadDocument copy = DwgReader.Read(new MemoryStream(stream.ToArray()), configuration, this.onNotification);
		Assert.Empty(copy.GetCadObjects<UnknownNonGraphicalObject>().Where(o => o.RawData != null));
	}
}

using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Objects;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO;

public class DimensionAssociationTests
{
	public static TheoryData<string> Versions { get; } = new()
	{
		"AC1014", "AC1015", "AC1018", "AC1021", "AC1024", "AC1027", "AC1032",
	};

	[Fact]
	public void SubentTypeHasAutoCadValues()
	{
		Assert.Equal(1, (int)SubentType.Face);
		Assert.Equal(2, (int)SubentType.Edge);
		Assert.Equal(3, (int)SubentType.Vertex);
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void SampleAssociationsAreReadCompletely(string version)
	{
		CadDocument dwg = readSample(version);
		List<DimensionAssociation> list = associations(dwg);

		Assert.Equal(3, list.Count);
		Assert.All(list, a =>
		{
			Assert.False(a.IsIncomplete);
			Assert.NotNull(a.AssociatedObject);
			Assert.Contains(new[] { a.FirstPointRef, a.SecondPointRef, a.ThirdPointRef, a.FourthPointRef },
				p => p != null && p.MainObjects.Count > 0);
		});

		//There is no DXF sample of R14
		if (version != "AC1014")
		{
			CadDocument dxf = DxfReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}_ascii.dxf"));
			Assert.Equal(describe(dwg), describe(dxf));
		}
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void AssociationsSurviveDwgRoundtrip(string version)
	{
		CadDocument doc = readSample(version);

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		CadDocument read = DwgReader.Read(new MemoryStream(stream.ToArray()));

		Assert.Equal(describe(doc), describe(read));
	}

	[Theory]
	[MemberData(nameof(Versions))]
	public void AssociationsSurviveDxfRoundtrip(string version)
	{
		CadDocument doc = readSample(version);

		MemoryStream stream = new MemoryStream();
		using (DxfWriter writer = new DxfWriter(stream, doc, false))
		{
			writer.Write();
		}
		CadDocument read = DxfReader.Read(new MemoryStream(stream.ToArray()));

		Assert.Equal(describe(doc), describe(read));
	}

	private static CadDocument readSample(string version)
	{
		return DwgReader.Read(Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg"));
	}

	private static List<DimensionAssociation> associations(CadDocument doc)
	{
		return doc.Entities.OfType<Dimension>()
			.Where(d => d.XDictionary != null)
			.SelectMany(d => d.XDictionary.OfType<DimensionAssociation>())
			.OrderBy(a => a.AssociatedObject?.Handle)
			.ToList();
	}

	private static List<string> describe(CadDocument doc)
	{
		return associations(doc)
			.Select(a => $"{a.AssociatedObject?.Handle:X} {a.AssociativityFlags} {a.IsTransSpace} {a.RotatedDimensionType}: "
				+ string.Join(" | ", new[] { a.FirstPointRef, a.SecondPointRef, a.ThirdPointRef, a.FourthPointRef }.Select(describe)))
			.ToList();
	}

	private static string describe(DimensionAssociation.OsnapPointRef point)
	{
		if (point == null)
		{
			return "-";
		}

		return string.Format(CultureInfo.InvariantCulture, "{0} [{1}] {2} {3} [{4}] {5} {6} {7:F6} {8:F6} {9:F6} {10:F6} > {11}",
			point.ObjectOsnapType, handles(point.MainObjects), point.SubentType, point.GsMarker,
			handles(point.IntersectionObjects), point.IntersectionSubType, point.IntersectionGsMarker,
			point.OsnapPoint.X, point.OsnapPoint.Y, point.OsnapPoint.Z, point.GeometryParameter,
			describe(point.LastPointRef));
	}

	private static string handles(IEnumerable<CadObject> objects)
	{
		return string.Join(",", objects.Select(o => o.Handle.ToString("X")));
	}
}

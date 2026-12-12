using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace ACadSharp.Tests.IO.DXF;

public class DxfColorCodesTests
{
	[Theory]
	[InlineData(ACadVersion.AC1015, false)]
	[InlineData(ACadVersion.AC1018, true)]
	[InlineData(ACadVersion.AC1032, true)]
	public void EntityTrueColorAndTransparencyOnlyFromR2004(ACadVersion version, bool trueColors)
	{
		CadDocument doc = new CadDocument(version);
		Line line = new Line(XYZ.Zero, new XYZ(1, 1, 0));
		line.Color = new Color(255, 0, 0);
		line.Transparency = new Transparency(50);
		doc.Entities.Add(line);

		byte[] dxf = write(doc);
		List<(string Code, string Value)> groups = sectionGroups(dxf, "ENTITIES");

		Assert.Equal(trueColors, groups.Any(g => g.Code == "420"));
		Assert.Equal(trueColors, groups.Any(g => g.Code == "440"));

		Line read = DxfReader.Read(new MemoryStream(dxf)).Entities.OfType<Line>().Single();
		if (trueColors)
		{
			Assert.Equal(new Color(255, 0, 0), read.Color);
		}
		else
		{
			//The closest color index
			Assert.Contains(groups, g => g.Code == "62" && g.Value == "1");
			Assert.Equal(1, read.Color.Index);
		}
	}

	[Theory]
	[InlineData(ACadVersion.AC1015, false)]
	[InlineData(ACadVersion.AC1018, true)]
	public void LayerTrueColorOnlyFromR2004(ACadVersion version, bool trueColors)
	{
		CadDocument doc = new CadDocument(version);
		doc.Layers.Add(new Layer("RED_LAYER") { Color = new Color(255, 0, 0) });

		List<(string Code, string Value)> groups = sectionGroups(write(doc), "TABLES");
		int start = groups.FindIndex(g => g.Code == "2" && g.Value == "RED_LAYER");
		int end = groups.FindIndex(start, g => g.Code == "0");

		Assert.True(start > 0);
		Assert.Equal(trueColors, groups.Skip(start).Take(end - start).Any(g => g.Code == "420"));
	}

	[Fact]
	public void EntityLayerIsAlwaysWritten()
	{
		CadDocument doc = new CadDocument();
		doc.Entities.Add(new Line(XYZ.Zero, new XYZ(1, 1, 0)));

		List<(string Code, string Value)> groups = sectionGroups(write(doc), "ENTITIES");

		Assert.Contains(groups, g => g.Code == "8" && g.Value == Layer.DefaultName);
	}

	private static byte[] write(CadDocument doc)
	{
		MemoryStream stream = new MemoryStream();
		using (DxfWriter writer = new DxfWriter(stream, doc, false))
		{
			writer.Write();
		}

		return stream.ToArray();
	}

	//Code / value pairs of a section of an ASCII DXF file
	private static List<(string Code, string Value)> sectionGroups(byte[] dxf, string section)
	{
		string[] lines = Encoding.ASCII.GetString(dxf).Replace("\r\n", "\n").Split('\n');
		List<(string, string)> groups = new List<(string, string)>();
		bool inside = false;
		for (int i = 0; i + 1 < lines.Length; i += 2)
		{
			string code = lines[i].Trim();
			string value = lines[i + 1].Trim();
			if (code == "2" && value == section)
			{
				inside = true;
				continue;
			}

			if (inside && code == "0" && value == "ENDSEC")
			{
				break;
			}

			if (inside)
			{
				groups.Add((code, value));
			}
		}

		return groups;
	}
}

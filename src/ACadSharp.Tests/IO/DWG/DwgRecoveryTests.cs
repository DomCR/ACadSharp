using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class DwgRecoveryTests
{
	private const int _lines = 3000;

	public static TheoryData<string> Samples { get; } = new()
	{
		"AC1014", "AC1015", "AC1018", "AC1021", "AC1024", "AC1027", "AC1032",
	};

	[Theory]
	[InlineData(ACadVersion.AC1015, 0.5)]
	[InlineData(ACadVersion.AC1018, 0.4)]
	[InlineData(ACadVersion.AC1018, 0.6)]
	[InlineData(ACadVersion.AC1024, 0.5)]
	[InlineData(ACadVersion.AC1032, 0.5)]
	public void DamagedDrawingIsRecovered(ACadVersion version, double position)
	{
		byte[] bytes = writeLines(version);
		//64 damaged bytes in the object data
		int start = (int)(bytes.Length * position);
		for (int i = 0; i < 64; i++)
		{
			bytes[start + i] ^= 0x5A;
		}

		List<NotificationEventArgs> errors = new List<NotificationEventArgs>();
		CadDocument doc = DwgReader.Read(new MemoryStream(bytes), new DwgReaderConfiguration { Failsafe = true }, (s, e) =>
		{
			if (e.NotificationType == NotificationType.Error)
			{
				errors.Add(e);
			}
		});

		List<Line> lines = doc.Entities.OfType<Line>().ToList();
		Assert.NotEmpty(errors);
		//Damaged objects are skipped, none is read with wrong values
		Assert.All(lines, isOriginal);
		Assert.True(lines.Count >= _lines * 2 / 3, $"{lines.Count} of {_lines} lines recovered");
	}

	[Theory]
	[InlineData(ACadVersion.AC1015)]
	[InlineData(ACadVersion.AC1018)]
	[InlineData(ACadVersion.AC1032)]
	public void UndamagedDrawingLosesNothingInRecovery(ACadVersion version)
	{
		List<NotificationEventArgs> errors = new List<NotificationEventArgs>();
		CadDocument doc = DwgReader.Read(new MemoryStream(writeLines(version)), new DwgReaderConfiguration { Failsafe = true }, (s, e) =>
		{
			if (e.NotificationType == NotificationType.Error)
			{
				errors.Add(e);
			}
		});

		Assert.Empty(errors);
		Assert.Equal(_lines, doc.Entities.OfType<Line>().Count());
	}

	[Theory]
	[MemberData(nameof(Samples))]
	public void SamplesPassTheObjectChecks(string version)
	{
		string path = Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg");
		List<NotificationEventArgs> errors = new List<NotificationEventArgs>();
		CadDocument recovered = DwgReader.Read(path, new DwgReaderConfiguration { Failsafe = true }, (s, e) =>
		{
			if (e.NotificationType == NotificationType.Error)
			{
				errors.Add(e);
			}
		});

		Assert.Empty(errors.Select(e => e.Message));
		Assert.Equal(DwgReader.Read(path).Entities.Count(), recovered.Entities.Count());
	}

	private static byte[] writeLines(ACadVersion version)
	{
		CadDocument doc = new CadDocument(version);
		for (int i = 0; i < _lines; i++)
		{
			doc.Entities.Add(new Line(new XYZ(i, 0, 0), new XYZ(i, 1, 0)));
		}

		MemoryStream stream = new MemoryStream();
		DwgWriter.Write(stream, doc);
		return stream.ToArray();
	}

	private static void isOriginal(Line line)
	{
		double x = line.StartPoint.X;
		Assert.True(x >= 0 && x < _lines && x == Math.Floor(x), $"Unexpected line {line.StartPoint} {line.EndPoint}");
		Assert.Equal(new XYZ(x, 0, 0), line.StartPoint);
		Assert.Equal(new XYZ(x, 1, 0), line.EndPoint);
	}
}

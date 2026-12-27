using ACadSharp.Classes;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.IO.DWG;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class TchTextReaderTests
{
	private static readonly Lazy<string> s_repositoryRoot = new Lazy<string>(FindRepositoryRoot);

	[Fact]
	public void Default_Configuration_Does_Not_Expose_TchText()
	{
		var document = ReadFixture("t30-native-tch-text-AC1032.dwg", new DwgReaderConfiguration());

		Assert.DoesNotContain(document.Entities, entity => entity is TchText);
		Assert.DoesNotContain(document.Entities.OfType<UnknownEntity>(), entity => entity.ObjectName == "TCH_TEXT");
	}

	[Fact]
	public void Default_Configuration_Keeps_TchText_As_Unknown_When_Unknown_Is_Kept()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			KeepUnknownEntities = true,
		};

		var document = ReadFixture("t30-native-tch-text-AC1032.dwg", configuration, notifications);

		Assert.DoesNotContain(document.Entities, entity => entity is TchText);
		var unknown = Assert.Single(document.Entities.OfType<UnknownEntity>());
		Assert.Equal("TCH_TEXT", unknown.ObjectName);
		Assert.Equal(0x2B6UL, unknown.Handle);
		Assert.Contains(notifications, item => item.Message.Contains("TCH_TEXT") && item.Message.Contains("UnknownEntity"));
		Assert.DoesNotContain(notifications, item => item.Message.Contains("TchText carrier"));
	}

	[Fact]
	public void OptIn_Retains_ReadOnly_TchText_When_Unknown_Is_Not_Kept()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			ReadTchTextEntities = true,
		};

		var document = ReadFixture("t30-native-tch-text-AC1032.dwg", configuration, notifications);

		var tchText = Assert.Single(document.Entities.OfType<TchText>());
		Assert.Equal(0x2B6UL, tchText.Handle);
		Assert.Equal(0x1FUL, tchText.OwnerHandle);
		Assert.Equal("TCH_TEXT", tchText.ObjectName);
		Assert.Equal("TDbText", tchText.SubclassMarker);
		Assert.Equal("PUB_TEXT", tchText.Layer.Name);
		Assert.NotNull(tchText.DxfClass);
		Assert.Equal("TCH_TEXT", tchText.DxfClass.DxfName);
		Assert.Equal("TDbText", tchText.DxfClass.CppClassName);
		Assert.True(tchText.DxfClass.IsAnEntity);

		Assert.Same(TchTextReadState.TextHeightRotation, tchText.ReadState);
		Assert.Equal(TchTextSupportStatus.Partial, tchText.ReadState.Status);
		Assert.Equal(new[] { "payload beyond text, height and rotation" }, tchText.ReadState.UnsupportedScopes.ToArray());
		Assert.Equal("CLEANROOM 天正文字 2026", tchText.Value);
		Assert.Equal(350.0, tchText.Height);
		Assert.Equal(0.0, tchText.Rotation);
		Assert.True(tchText.HasRawPayloadSnapshot);
		Assert.Equal(842, tchText.RawPayloadLength);
		Assert.Equal(842, tchText.RawPayloadSnapshot.Length);

		Assert.DoesNotContain(document.Entities, entity => entity is UnknownEntity);
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchText carrier"));
		Assert.Equal(NotificationType.Warning, notice.NotificationType);
		Assert.Contains("0x2B6", notice.Message);
		Assert.Contains("text, height and rotation were decoded", notice.Message);
		Assert.DoesNotContain(notifications, item => item.Message.Contains("does not implement"));
	}

	[Fact]
	public void OptIn_Does_Not_Retype_Ordinary_Text_Or_Other_Tch_Types()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			KeepUnknownEntities = true,
			ReadTchTextEntities = true,
		};

		var document = ReadFixture("t30-native-text-mixed-AC1032.dwg", configuration, notifications);

		var tchText = Assert.Single(document.Entities.OfType<TchText>());
		Assert.Equal(0x2B6UL, tchText.Handle);
		Assert.Equal("CLEANROOM 天正文字 2026", tchText.Value);
		Assert.Equal(350.0, tchText.Height);
		Assert.Equal(0.0, tchText.Rotation);

		var plainText = Assert.Single(document.Entities.OfType<TextEntity>());
		Assert.Equal(0x362UL, plainText.Handle);
		Assert.Equal("PLAIN CAD MIXED 2026", plainText.Value);
		Assert.Equal(1000, plainText.InsertPoint.X);
		Assert.Equal(500, plainText.InsertPoint.Y);
		Assert.Equal(0, plainText.InsertPoint.Z);
		Assert.Equal(250, plainText.Height);
		Assert.Equal(0, plainText.Rotation);
		Assert.Equal(1, plainText.WidthFactor);
		Assert.Equal("Standard", plainText.Style.Name);
		Assert.Equal("0", plainText.Layer.Name);

		var unknown = Assert.Single(document.Entities.OfType<UnknownEntity>());
		Assert.Equal("TCH_MTEXT", unknown.ObjectName);
		Assert.Equal(0x361UL, unknown.Handle);
		Assert.Equal(3, document.Entities.Count(entity =>
			entity is TchText || entity is TextEntity || entity is UnknownEntity));
		Assert.DoesNotContain(notifications, item => item.Message.Contains("does not implement"));
	}

	[Fact]
	public void OptIn_Leaves_TchMText_As_Unknown()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			KeepUnknownEntities = true,
			ReadTchTextEntities = true,
		};

		var document = ReadFixture("t30-native-tch-mtext-AC1032.dwg", configuration, notifications);

		Assert.DoesNotContain(document.Entities, entity => entity is TchText);
		var unknown = Assert.Single(document.Entities.OfType<UnknownEntity>());
		Assert.Equal("TCH_MTEXT", unknown.ObjectName);
		Assert.Equal(0xE1UL, unknown.Handle);
		Assert.DoesNotContain(notifications, item => item.Message.Contains("TchText carrier"));
	}

	[Fact]
	public void Class_Definition_Must_Match_Exact_Supported_Contract()
	{
		var dxfClass = new DxfClass
		{
			DxfName = "TCH_TEXT",
			CppClassName = "TDbText",
			IsAnEntity = true,
		};

		Assert.True(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1027, dxfClass));
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, null));

		dxfClass.IsAnEntity = false;
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.IsAnEntity = true;

		dxfClass.DxfName = "TCH_MTEXT";
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.DxfName = "tch_text";
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.DxfName = "TCH_TEXT";

		dxfClass.CppClassName = "TDbMText";
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.CppClassName = "tdbtext";
		Assert.False(TchText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
	}

	[Fact]
	public void TchText_Public_Contract_Exposes_Only_ReadOnly_Decoded_Fields()
	{
		var names = typeof(TchText)
			.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
			.Select(property => property.Name)
			.OrderBy(name => name, StringComparer.Ordinal)
			.ToArray();

		Assert.Equal(
			new[]
			{
				"DxfClass",
				"HasRawPayloadSnapshot",
				"Height",
				"ObjectName",
				"ObjectType",
				"OwnerHandle",
				"RawPayloadLength",
				"ReadState",
				"Rotation",
				"SubclassMarker",
				"Value",
			},
			names);
		Assert.All(
			typeof(TchText).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
			property => Assert.True(property.SetMethod == null || !property.SetMethod.IsPublic));
		Assert.True(typeof(Entity).IsAssignableFrom(typeof(TchText)));
		Assert.False(typeof(TextEntity).IsAssignableFrom(typeof(TchText)));
		Assert.False(typeof(MText).IsAssignableFrom(typeof(TchText)));
	}

	[Fact]
	public void Native_Numeric_Holdouts_Decode_Height_And_Rotation_Without_Heuristics()
	{
		const string directory = "text-decoder-witness";
		string manifest = File.ReadAllText(Fixture(Path.Combine(directory, "manifest.json")));

		var heightCases = ManifestItems(manifest, "heightCases").ToArray();
		Assert.NotEmpty(heightCases);
		foreach (string item in heightCases)
		{
			string file = ManifestString(item, "file");
			Assert_Equal_File_Hash(Path.Combine(directory, file), ManifestString(item, "sha256"));
			var tch = ReadSingleTchText(Path.Combine(directory, file));
			double expected = ManifestNumber(item, "expectedHeight");
			Assert.Equal(expected, tch.Height.Value, 10);
			Assert.Equal(0.0, tch.Rotation.Value, 10);
			Assert.Equal("CLEANROOM 天正文字 2026", tch.Value);
			Assert.Equal(TchTextSupportStatus.Partial, tch.ReadState.Status);
		}

		var rotationCases = ManifestItems(manifest, "rotationCases").ToArray();
		Assert.NotEmpty(rotationCases);
		foreach (string item in rotationCases)
		{
			string file = ManifestString(item, "file");
			Assert_Equal_File_Hash(Path.Combine(directory, file), ManifestString(item, "sha256"));
			var tch = ReadSingleTchText(Path.Combine(directory, file));
			double expected = ManifestNumber(item, "expectedRadians");
			Assert.True(
				Math.Abs(expected - tch.Rotation.Value) < 1e-10,
				$"{ManifestString(item, "id")}: expected radians {expected:R}, got {tch.Rotation.Value:R}");
			Assert.Equal(350.0, tch.Height.Value, 10);
			Assert.Equal("CLEANROOM 天正文字 2026", tch.Value);
			Assert.Equal(TchTextSupportStatus.Partial, tch.ReadState.Status);
		}
	}

	[Fact]
	public void Decoder_Rejects_Missing_And_Truncated_Payloads_Without_Throwing()
	{
		var entity = ReadSingleTchText("t30-native-tch-text-AC1032.dwg");
		byte[] raw = entity.RawPayloadSnapshot.ToArray();
		long dataBits = entity.RawPayloadBitLength;
		Assert.InRange(dataBits, 1, raw.Length * 8L);
		Assert.True(TchTextPayloadDecoder.TryDecode(raw, dataBits, out _, out _, out _));
		Assert.False(TchTextPayloadDecoder.TryDecode(null, 0, out _, out _, out _));
		Assert.False(TchTextPayloadDecoder.TryDecode(raw, 0, out _, out _, out _));
		Assert.False(TchTextPayloadDecoder.TryDecode(raw, raw.Length * 8L + 1, out _, out _, out _));
		Assert.False(TchTextPayloadDecoder.TryDecode(raw, dataBits - 9, out _, out _, out _));

		byte[] noStreamFlag = (byte[])raw.Clone();
		int flagByte = (int)((dataBits - 1) >> 3);
		noStreamFlag[flagByte] &= (byte)~(1 << (7 - (int)((dataBits - 1) & 7)));
		Assert.False(TchTextPayloadDecoder.TryDecode(noStreamFlag, dataBits, out _, out _, out _));

		Assert.True(TchTextPayloadDecoder.TryGetDigits("\u0326\u0324", out string zero));
		Assert.Equal("0", zero);
		// A different high byte must not alias a valid native alphabet member.
		// U+0124 has the same low byte as U+0324 but is not part of the alphabet.
		Assert.False(TchTextPayloadDecoder.TryGetDigits("\u0124\u0324", out _));
	}

	[Fact]
	public void DwgWriter_Rejects_TchText_Before_Mutating_Document_Classes()
	{
		var document = CreateDocumentWithTchText();
		string before = ClassSnapshot(document);
		var notifications = new List<NotificationEventArgs>();
		using var stream = new NonClosingMemoryStream();

		var exception = Assert.Throws<NotSupportedException>(() =>
			DwgWriter.Write(stream, document, notification: (_, item) => notifications.Add(item)));

		Assert.Contains("TchText", exception.Message);
		Assert.Equal(0, stream.Length);
		Assert.Equal(before, ClassSnapshot(document));
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchText"));
		Assert.Equal(NotificationType.NotImplemented, notice.NotificationType);
	}

	[Fact]
	public void DxfWriter_Rejects_TchText_Before_Mutating_Document_Classes()
	{
		var document = CreateDocumentWithTchText();
		string before = ClassSnapshot(document);
		var notifications = new List<NotificationEventArgs>();
		using var stream = new NonClosingMemoryStream();

		var exception = Assert.Throws<NotSupportedException>(() =>
			DxfWriter.Write(stream, document, notification: (_, item) => notifications.Add(item)));

		Assert.Contains("TchText", exception.Message);
		Assert.Equal(0, stream.Length);
		Assert.Equal(before, ClassSnapshot(document));
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchText"));
		Assert.Equal(NotificationType.NotImplemented, notice.NotificationType);
	}

	private static CadDocument CreateDocumentWithTchText()
	{
		var document = new CadDocument(ACadVersion.AC1032);
		var dxfClass = new DxfClass
		{
			DxfName = "TCH_TEXT",
			CppClassName = "TDbText",
			IsAnEntity = true,
			ClassNumber = 777,
			InstanceCount = 42,
		};
		document.Classes.Add(dxfClass);

		var tchText = new TchText(dxfClass) { Handle = 0x2B6 };
		document.Entities.Add(tchText);
		return document;
	}

	private static string ClassSnapshot(CadDocument document)
	{
		return string.Join(
			"|",
			document.Classes.Select(item => $"{item.DxfName}:{item.ClassNumber}:{item.InstanceCount}"));
	}

	private static CadDocument ReadFixture(
		string fixtureFileName,
		DwgReaderConfiguration configuration,
		List<NotificationEventArgs> notifications = null)
	{
		return DwgReader.Read(
			Fixture(fixtureFileName),
			configuration,
			(_, item) => notifications?.Add(item));
	}

	private static TchText ReadSingleTchText(string fileName)
	{
		var document = ReadFixture(
			fileName,
			new DwgReaderConfiguration { ReadTchTextEntities = true });
		return Assert.Single(document.Entities.OfType<TchText>());
	}

	private static void Assert_Equal_File_Hash(string relativePath, string expectedSha256)
	{
		byte[] hash;
		using (var sha = System.Security.Cryptography.SHA256.Create())
		{
			hash = sha.ComputeHash(File.ReadAllBytes(Fixture(relativePath)));
		}

		string actual = BitConverter.ToString(hash).Replace("-", string.Empty);
		Assert.Equal(expectedSha256.ToUpperInvariant(), actual);
	}

	// The test project also builds for net48, where System.Text.Json is not
	// referenced. The committed manifest only contains flat objects with
	// string and number members, so read those members without another test
	// dependency.
	private static IEnumerable<string> ManifestItems(string json, string arrayName)
	{
		int property = json.IndexOf("\"" + arrayName + "\"", StringComparison.Ordinal);
		if (property < 0)
		{
			throw new FormatException($"Manifest array '{arrayName}' was not found.");
		}

		int start = json.IndexOf('[', property);
		int end = json.IndexOf(']', start);
		if (start < 0 || end < 0)
		{
			throw new FormatException($"Manifest array '{arrayName}' is incomplete.");
		}

		string section = json.Substring(start + 1, end - start - 1);
		return Regex.Matches(section, @"\{[^{}]*\}").Cast<Match>().Select(match => match.Value);
	}

	private static string ManifestString(string item, string name)
	{
		var match = Regex.Match(item, "\"" + name + "\"\\s*:\\s*\"([^\"]+)\"");
		Assert.True(match.Success, $"Manifest string '{name}' was not found in: {item}");
		return match.Groups[1].Value;
	}

	private static double ManifestNumber(string item, string name)
	{
		var match = Regex.Match(item, "\"" + name + "\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)");
		Assert.True(match.Success, $"Manifest number '{name}' was not found in: {item}");
		return double.Parse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
	}

	private static string Fixture(string fileName)
	{
		string path = Path.Combine(
			s_repositoryRoot.Value,
			"eng",
			"cleanroom",
			"fixtures",
			"tianzheng-t30",
			fileName);
		if (!File.Exists(path))
		{
			throw new FileNotFoundException("Clean-room fixture was not found.", path);
		}

		return path;
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory != null)
		{
			string fixtureRoot = Path.Combine(
				directory.FullName,
				"eng",
				"cleanroom",
				"fixtures",
				"tianzheng-t30");
			if (File.Exists(Path.Combine(fixtureRoot, "t30-native-tch-text-AC1032.dwg")))
			{
				return directory.FullName;
			}

			directory = directory.Parent;
		}

		throw new DirectoryNotFoundException("Repository root containing clean-room fixtures was not found.");
	}

	private sealed class NonClosingMemoryStream : MemoryStream
	{
		protected override void Dispose(bool disposing)
		{
		}
	}
}

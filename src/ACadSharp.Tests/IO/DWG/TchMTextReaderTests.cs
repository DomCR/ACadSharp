using ACadSharp.Classes;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.IO.DWG;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class TchMTextReaderTests
{
	private static readonly Lazy<string> s_repositoryRoot = new Lazy<string>(FindRepositoryRoot);

	private const string NativeMain = "t30-native-tch-mtext-AC1032.dwg";
	private const string NativeMixed = "t30-native-text-mixed-AC1032.dwg";
	private const string PilotSeed = "text-mtext-multivalue-witness/dwg/pilot-seed.dwg";
	private const string PilotCycle1 = "text-mtext-multivalue-witness/dwg/cycle1-reopen-resave.dwg";
	private const string PilotCycle2 = "text-mtext-multivalue-witness/dwg/cycle2-reopen-resave.dwg";
	private const string MainRawValue = "天正多行文字 CLEANROOM\r\r\n第一行 墙厚 200 mm\r\r\nSecond line alpha beta 2026";
	private const string MixedRawValue = "组合图 TCH_MTEXT\r\r\n第二行 混合文字对象 2026";
	private const string PilotRawValue = "MTEXT PILOT 基准\r\n";

	[Fact]
	public void Default_Configuration_Does_Not_Expose_TchMText()
	{
		var notifications = new List<NotificationEventArgs>();
		var document = ReadFixture(NativeMain, new DwgReaderConfiguration(), notifications);

		Assert.DoesNotContain(document.Entities, entity => entity is TchMText);
		Assert.DoesNotContain(document.Entities, entity => entity is UnknownEntity);
		Assert.DoesNotContain(document.Entities.OfType<TchText>(), _ => true);
		Assert.DoesNotContain(notifications, item => item.Message.Contains("TchMText carrier"));
	}

	[Fact]
	public void TchText_OptIn_Alone_Leaves_TchMText_As_Unknown()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			KeepUnknownEntities = true,
			ReadTchTextEntities = true,
		};

		var document = ReadFixture(NativeMain, configuration, notifications);

		Assert.DoesNotContain(document.Entities, entity => entity is TchMText);
		var unknown = Assert.Single(document.Entities.OfType<UnknownEntity>());
		Assert.Equal("TCH_MTEXT", unknown.ObjectName);
		Assert.Equal(0xE1UL, unknown.Handle);
		Assert.DoesNotContain(notifications, item => item.Message.Contains("TchMText carrier"));
	}

	[Fact]
	public void OptIn_Retains_ReadOnly_TchMText_With_Raw_Line_Separators()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			ReadTchMTextEntities = true,
		};

		var document = ReadFixture(NativeMain, configuration, notifications);

		var tchMText = Assert.Single(document.Entities.OfType<TchMText>());
		Assert.Equal(0xE1UL, tchMText.Handle);
		Assert.Equal("TCH_MTEXT", tchMText.ObjectName);
		Assert.Equal("TDbMText", tchMText.SubclassMarker);
		Assert.Equal("PUB_TEXT", tchMText.Layer.Name);
		Assert.NotNull(tchMText.DxfClass);
		Assert.Equal("TCH_MTEXT", tchMText.DxfClass.DxfName);
		Assert.Equal("TDbMText", tchMText.DxfClass.CppClassName);
		Assert.True(tchMText.DxfClass.IsAnEntity);

		Assert.Same(TchMTextReadState.RawText, tchMText.ReadState);
		Assert.Equal(TchTextSupportStatus.Partial, tchMText.ReadState.Status);
		Assert.Equal(new[] { "payload beyond raw native text stream" }, tchMText.ReadState.UnsupportedScopes.ToArray());
		Assert.Equal(MainRawValue, tchMText.Value);
		Assert.DoesNotContain("\n", tchMText.Value.Replace("\r\r\n", string.Empty), StringComparison.Ordinal);
		Assert.False(tchMText.Value.EndsWith("\n", StringComparison.Ordinal));
		Assert.True(tchMText.HasRawPayloadSnapshot);
		// 1148 bytes are the full record data; the standard reader consumes
		// the common header before snapshotting 8993 bits (padded to 1125 bytes).
		Assert.Equal(1125, tchMText.RawPayloadLength);
		Assert.Equal(1125, tchMText.RawPayloadSnapshot.Length);
		Assert.Equal(8993, tchMText.RawPayloadBitLength);

		Assert.DoesNotContain(document.Entities, entity => entity is UnknownEntity);
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchMText carrier"));
		Assert.Equal(NotificationType.Warning, notice.NotificationType);
		Assert.Contains("0xE1", notice.Message);
		Assert.Contains("raw text stream was decoded", notice.Message);
		Assert.DoesNotContain(notifications, item => item.Message.Contains("does not implement"));
	}

	[Fact]
	public void TchMText_OptIn_Is_Independent_From_TchText_And_Ordinary_Text()
	{
		var notifications = new List<NotificationEventArgs>();
		var configuration = new DwgReaderConfiguration
		{
			KeepUnknownEntities = true,
			ReadTchMTextEntities = true,
		};

		var document = ReadFixture(NativeMixed, configuration, notifications);

		var tchMText = Assert.Single(document.Entities.OfType<TchMText>());
		Assert.Equal(0x361UL, tchMText.Handle);
		Assert.Equal(MixedRawValue, tchMText.Value);
		Assert.Equal("PUB_TEXT", tchMText.Layer.Name);

		var plainText = Assert.Single(document.Entities.OfType<TextEntity>());
		Assert.Equal(0x362UL, plainText.Handle);
		Assert.Equal("PLAIN CAD MIXED 2026", plainText.Value);
		Assert.Equal(1000, plainText.InsertPoint.X);
		Assert.Equal(500, plainText.InsertPoint.Y);
		Assert.Equal(0, plainText.InsertPoint.Z);
		Assert.Equal(250, plainText.Height);
		Assert.Equal(0, plainText.Rotation);

		Assert.DoesNotContain(document.Entities, entity => entity is TchText);
		var unknown = Assert.Single(document.Entities.OfType<UnknownEntity>());
		Assert.Equal("TCH_TEXT", unknown.ObjectName);
		Assert.Equal(0x2B6UL, unknown.Handle);
		Assert.Equal(3, document.Entities.Count(entity =>
			entity is TchMText || entity is TextEntity || entity is UnknownEntity));
	}

	[Fact]
	public void Both_Text_Family_OptIns_Keep_Native_Classes_Separate()
	{
		var configuration = new DwgReaderConfiguration
		{
			ReadTchTextEntities = true,
			ReadTchMTextEntities = true,
		};

		var document = ReadFixture(NativeMixed, configuration);

		var tchText = Assert.Single(document.Entities.OfType<TchText>());
		Assert.Equal(0x2B6UL, tchText.Handle);
		Assert.Equal("CLEANROOM 天正文字 2026", tchText.Value);
		Assert.Equal(350.0, tchText.Height);
		Assert.Equal(0.0, tchText.Rotation);

		var tchMText = Assert.Single(document.Entities.OfType<TchMText>());
		Assert.Equal(0x361UL, tchMText.Handle);
		Assert.Equal(MixedRawValue, tchMText.Value);

		Assert.Single(document.Entities.OfType<TextEntity>());
		Assert.DoesNotContain(document.Entities, entity => entity is UnknownEntity);
	}

	[Theory]
	[InlineData(PilotSeed)]
	[InlineData(PilotCycle1)]
	[InlineData(PilotCycle2)]
	public void Native_Pilot_Cycles_Preserve_Raw_Text_With_Trailing_Line_Separator(string fixture)
	{
		var document = ReadFixture(
			fixture,
			new DwgReaderConfiguration { ReadTchMTextEntities = true });

		var entities = document.Entities.OfType<TchMText>().OrderBy(entity => entity.Handle).ToArray();
		Assert.Equal(2, entities.Length);
		Assert.Equal(new[] { 0x359UL, 0x35AUL }, entities.Select(entity => entity.Handle));
		Assert.All(entities, entity =>
		{
			Assert.Equal(PilotRawValue, entity.Value);
			Assert.Equal("PUB_TEXT", entity.Layer.Name);
			Assert.Same(TchMTextReadState.RawText, entity.ReadState);
			Assert.True(entity.HasRawPayloadSnapshot);
			Assert.InRange(entity.RawPayloadLength, 1, entity.RawPayloadSnapshot.Length);
			Assert.True(entity.RawPayloadBitLength <= entity.RawPayloadLength * 8L);
		});
		Assert.DoesNotContain(document.Entities, entity => entity is UnknownEntity);
	}

	[Fact]
	public void Class_Definition_Must_Match_Exact_Supported_Contract()
	{
		var dxfClass = new DxfClass
		{
			DxfName = "TCH_MTEXT",
			CppClassName = "TDbMText",
			IsAnEntity = true,
		};

		Assert.True(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1027, dxfClass));
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, null));

		dxfClass.IsAnEntity = false;
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.IsAnEntity = true;

		dxfClass.DxfName = "TCH_TEXT";
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.DxfName = "tch_mtext";
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.DxfName = "TCH_MTEXT";

		dxfClass.CppClassName = "TDbText";
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
		dxfClass.CppClassName = "tdbmtext";
		Assert.False(TchMText.IsSupportedClassDefinition(ACadVersion.AC1032, dxfClass));
	}

	[Fact]
	public void TchMText_Public_Contract_Exposes_No_Unverified_Numeric_Fields()
	{
		var names = typeof(TchMText)
			.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
			.Select(property => property.Name)
			.OrderBy(name => name, StringComparer.Ordinal)
			.ToArray();

		Assert.Equal(
			new[]
			{
				"DxfClass",
				"HasRawPayloadSnapshot",
				"ObjectName",
				"ObjectType",
				"OwnerHandle",
				"RawPayloadLength",
				"ReadState",
				"SubclassMarker",
				"Value",
			},
			names);
		Assert.All(
			typeof(TchMText).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
			property => Assert.True(property.SetMethod == null || !property.SetMethod.IsPublic));
		Assert.True(typeof(Entity).IsAssignableFrom(typeof(TchMText)));
		Assert.False(typeof(TextEntity).IsAssignableFrom(typeof(TchMText)));
		Assert.False(typeof(MText).IsAssignableFrom(typeof(TchMText)));
		Assert.DoesNotContain(typeof(TchMText).GetProperties(), property => property.Name == "Height" || property.Name == "Rotation");
	}

	[Fact]
	public void Decoder_Rejects_Missing_Truncated_And_Malformed_Payloads_Without_Throwing()
	{
		var entity = Assert.Single(ReadFixture(
			NativeMain,
			new DwgReaderConfiguration { ReadTchMTextEntities = true }).Entities.OfType<TchMText>());
		byte[] raw = entity.RawPayloadSnapshot.ToArray();
		long dataBits = entity.RawPayloadBitLength;
		Assert.True(TchMTextPayloadDecoder.TryDecode(raw, dataBits, out string value));
		Assert.Equal(MainRawValue, value);
		Assert.False(TchMTextPayloadDecoder.TryDecode(null, 0, out _));
		Assert.False(TchMTextPayloadDecoder.TryDecode(raw, 0, out _));
		Assert.False(TchMTextPayloadDecoder.TryDecode(raw, raw.Length * 8L + 1, out _));
		Assert.False(TchMTextPayloadDecoder.TryDecode(raw, dataBits - 9, out _));

		byte[] noStreamFlag = (byte[])raw.Clone();
		int flagByte = (int)((dataBits - 1) >> 3);
		noStreamFlag[flagByte] &= (byte)~(1 << (7 - (int)((dataBits - 1) & 7)));
		Assert.False(TchMTextPayloadDecoder.TryDecode(noStreamFlag, dataBits, out _));

		Assert.True(TchMTextPayloadDecoder.IsWellFormedUtf16("天正😀"));
		Assert.False(TchMTextPayloadDecoder.IsWellFormedUtf16(null));
		Assert.False(TchMTextPayloadDecoder.IsWellFormedUtf16("\uD83D"));
		Assert.False(TchMTextPayloadDecoder.IsWellFormedUtf16("\uDE00"));
	}

	[Fact]
	public void DwgWriter_Rejects_TchMText_Before_Mutating_Document_Classes()
	{
		var document = CreateDocumentWithTchMText();
		string before = ClassSnapshot(document);
		var notifications = new List<NotificationEventArgs>();
		using var stream = new NonClosingMemoryStream();

		var exception = Assert.Throws<NotSupportedException>(() =>
			DwgWriter.Write(stream, document, notification: (_, item) => notifications.Add(item)));

		Assert.Contains("TchMText", exception.Message);
		Assert.Equal(0, stream.Length);
		Assert.Equal(before, ClassSnapshot(document));
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchMText"));
		Assert.Equal(NotificationType.NotImplemented, notice.NotificationType);
	}

	[Fact]
	public void DxfWriter_Rejects_TchMText_Before_Mutating_Document_Classes()
	{
		var document = CreateDocumentWithTchMText();
		string before = ClassSnapshot(document);
		var notifications = new List<NotificationEventArgs>();
		using var stream = new NonClosingMemoryStream();

		var exception = Assert.Throws<NotSupportedException>(() =>
			DxfWriter.Write(stream, document, notification: (_, item) => notifications.Add(item)));

		Assert.Contains("TchMText", exception.Message);
		Assert.Equal(0, stream.Length);
		Assert.Equal(before, ClassSnapshot(document));
		var notice = Assert.Single(notifications, item => item.Message.Contains("TchMText"));
		Assert.Equal(NotificationType.NotImplemented, notice.NotificationType);
	}

	private static CadDocument CreateDocumentWithTchMText()
	{
		var document = new CadDocument(ACadVersion.AC1032);
		var dxfClass = new DxfClass
		{
			DxfName = "TCH_MTEXT",
			CppClassName = "TDbMText",
			IsAnEntity = true,
			ClassNumber = 778,
			InstanceCount = 9,
		};
		document.Classes.Add(dxfClass);

		var tchMText = new TchMText(dxfClass) { Handle = 0xE1 };
		document.Entities.Add(tchMText);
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
			if (Directory.Exists(fixtureRoot))
			{
				return directory.FullName;
			}

			directory = directory.Parent;
		}

		throw new DirectoryNotFoundException("Repository root with clean-room fixtures was not found.");
	}

	private sealed class NonClosingMemoryStream : MemoryStream
	{
		protected override void Dispose(bool disposing)
		{
			// The writer is expected to fail before closing or mutating the stream.
			if (disposing && false)
			{
				base.Dispose(disposing);
			}
		}
	}
}

using ACadSharp.IO;
using ACadSharp.IO.DWG;
using ACadSharp.IO.Templates;
using ACadSharp.Objects;
using ACadSharp.Tables;
using System.Collections.Generic;
using Xunit;

namespace ACadSharp.Tests.IO.DWG;

public class TableStyleTextReferenceTests
{
	[Theory]
	[InlineData(null, null, false, false)]
	[InlineData(0, null, false, false)]
	[InlineData(415, null, false, true)]
	[InlineData(415, "missing", false, true)]
	[InlineData(33, null, true, false)]
	[InlineData(null, "font", true, false)]
	[InlineData(415, "font", true, false)]
	public void ResolveTableTextStyle(int? handle, string name, bool resolves, bool warns)
	{
		CadDocument document = new CadDocument(ACadVersion.AC1032);
		DwgDocumentBuilder builder = new DwgDocumentBuilder(document.Header.Version, document, new DwgReaderConfiguration());
		TextStyle font = new TextStyle("font") { Handle = 33 };
		builder.TextStyles.Add(font);
		builder.AddTemplate(new CadTableEntryTemplate<TextStyle>(font));

		TableStyle.ContentFormat format = new TableStyle.ContentFormat
		{
			Owner = new TableStyle("format")
		};
		var template = new CadTableStyleTemplate.CellContentFormatTemplate(format)
		{
			TextStyleHandle = (ulong?)handle,
			TextStyleName = name
		};
		List<NotificationEventArgs> warnings = new List<NotificationEventArgs>();
		builder.OnNotification += (_, notification) => warnings.Add(notification);

		template.Build(builder);

		Assert.Same(resolves ? font : null, format.TextStyle);
		if (warns)
		{
			var warning = Assert.Single(warnings);
			Assert.Equal(NotificationType.Warning, warning.NotificationType);
			Assert.Contains($"handle: {handle} | name: {name}", warning.Message);
		}
		else
		{
			Assert.Empty(warnings);
		}
	}
}

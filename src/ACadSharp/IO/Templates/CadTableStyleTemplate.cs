using ACadSharp.Objects;
using System.Collections.Generic;
using System.Linq;
using static ACadSharp.Objects.TableStyle;

namespace ACadSharp.IO.Templates;

internal partial class CadTableStyleTemplate : CadTemplate<TableStyle>
{
	public List<CadTableStyleTemplate.CadCellStyleTemplate> CellStyleTemplates { get; } = new();

	public CadTableStyleTemplate.CadCellStyleTemplate CurrentCellStyleTemplate { get; private set; }

	public CadTableStyleTemplate.CadCellStyleTemplate TableCellStyleTemplate { get; set; }

	public CadTableStyleTemplate() : base(new TableStyle())
	{
	}

	public CadTableStyleTemplate(TableStyle tableStyle) : base(tableStyle)
	{
	}

	public CadTableStyleTemplate.CadCellStyleTemplate CreateCurrentCellStyleTemplate()
	{
		this.CurrentCellStyleTemplate = new CadTableStyleTemplate.CadCellStyleTemplate();
		this.CellStyleTemplates.Add(this.CurrentCellStyleTemplate);
		return this.CurrentCellStyleTemplate;
	}

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);

		this.TableCellStyleTemplate?.Build(builder);

		List<CellStyle> styles = new List<CellStyle>();
		foreach (var item in this.CellStyleTemplates)
		{
			item.Build(builder);
			styles.Add(item.CellStyle);
		}

		if (this.tryGetCellStyle(TableStyle.CellStyle.DataCellStyleName, out CellStyle dataStyle))
		{
			styles.Remove(dataStyle);
			this.CadObject.DataCellStyle = dataStyle;
		}

		if (this.tryGetCellStyle(CellStyle.HeaderCellStyleName, out CellStyle headerStyle))
		{
			styles.Remove(headerStyle);
			this.CadObject.HeaderCellStyle = headerStyle;
		}

		if (this.tryGetCellStyle(CellStyle.TitleCellStyleName, out CellStyle titleStyle))
		{
			styles.Remove(titleStyle);
			this.CadObject.TitleCellStyle = titleStyle;
		}

		this.CadObject.CellStyles.AddRange(styles);
	}

	private bool tryGetCellStyle(string name, out CellStyle cellStyle)
	{
		var cellStyleTemplate = this.CellStyleTemplates
		.FirstOrDefault(s =>
		(s.CellStyle.Name != null && s.CellStyle.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
		|| s.CellStyle.Id == (name == CellStyle.TitleCellStyleName ? 1 : name == CellStyle.HeaderCellStyleName ? 2 : 3));

		if (cellStyleTemplate != null)
		{
			cellStyle = cellStyleTemplate.CellStyle;
			return true;
		}
		else
		{
			cellStyle = null;
			return false;
		}
	}
}
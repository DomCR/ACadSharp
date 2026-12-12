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

		//Classic format (the row styles without names, in the order data, title, header): assigned by their order, so they
		//are not taken as custom cell styles
		if (styles.Count >= 3 && styles.Take(3).All(s => string.IsNullOrEmpty(s.Name))
			&& !this.CellStyleTemplates.Any(t => !string.IsNullOrEmpty(t.CellStyle.Name)))
		{
			styles[0].Name = CellStyle.DataCellStyleName;
			styles[1].Name = CellStyle.TitleCellStyleName;
			styles[2].Name = CellStyle.HeaderCellStyleName;
			//They carry their content (text style, height, colors): without the flag the DWG writer leaves it out. Class and
			//id (not in this format) as in the default row styles: data 3, title 1, header 2
			foreach (var s in styles.Take(3))
			{
				s.HasData = true;
			}

			(styles[0].Id, styles[0].StyleClass) = (3, CellStyleClass.Label);
			(styles[1].Id, styles[1].StyleClass) = (1, CellStyleClass.Data);
			(styles[2].Id, styles[2].StyleClass) = (2, CellStyleClass.Data);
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
			s.CellStyle.Name != null
			&& s.CellStyle.Name.Equals(
			name,
			System.StringComparison.OrdinalIgnoreCase));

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
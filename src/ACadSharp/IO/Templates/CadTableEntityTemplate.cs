using System.Linq;
using ACadSharp.Entities;
using ACadSharp.Objects;
using System.Collections.Generic;
using static ACadSharp.Entities.TableEntity;
using static ACadSharp.IO.Templates.CadTableStyleTemplate;

namespace ACadSharp.IO.Templates;

internal partial class CadTableEntityTemplate : CadInsertTemplate
{
	public ulong? BlockOwnerHandle { get; set; }

	public List<CadTableCellTemplate> CadTableCellTemplates { get; } = new();

	public List<CadTableComponentTemplate> CadTableComponentTemplates { get; } = new();

	public Cell CurrentCell { get { return this.CurrentCellTemplate.Cell; } }

	public CadTableCellTemplate CurrentCellTemplate { get; private set; }

	public List<ulong> FieldHandles { get; } = new();

	public double? HorizontalMargin { get; set; }

	public ulong? NullHandle { get; set; }

	public ulong? StyleHandle { get; set; }

	public TableEntity TableEntity { get { return this.CadObject as TableEntity; } }

	public CadCellStyleTemplate CellStyleTemplate { get; set; }

	private int _currCellIndex = 0;

	public CadTableEntityTemplate() : base(new TableEntity())
	{
	}

	public CadTableEntityTemplate(TableEntity table) : base(table)
	{
	}

	public void CreateCell(CellType type)
	{
		var rowIndex = this._currCellIndex / this.TableEntity.Columns.Count;

		var cell = new Cell();
		cell.Type = type;

		this.TableEntity.Rows[rowIndex].Cells.Add(cell);

		this.CurrentCellTemplate = new CadTableCellTemplate(cell);

		this.CadTableCellTemplates.Add(this.CurrentCellTemplate);

		this._currCellIndex++;
	}

	protected override void build(CadDocumentBuilder builder)
	{
		base.build(builder);

		if (builder.TryGetObjectTemplate<CadTableStyleTemplate>(this.StyleHandle, out var tableStyle))
		{
			this.TableEntity.Style = tableStyle.CadObject;
			tableStyle.Build(builder);
		}
		else
		{
			builder.Notify($"[{nameof(TableStyle)}] {this.StyleHandle} not found for table with handle {this.CadObject.Handle}", NotificationType.Warning);
		}

		foreach (var cellTemplate in this.CadTableCellTemplates)
		{
			cellTemplate.Build(builder);
			int id = cellTemplate.StyleId;
			cellTemplate.Cell.Style = id == 1 ? this.TableEntity.Style.TitleCellStyle
				: id == 2 ? this.TableEntity.Style.HeaderCellStyle
				: id == 3 ? this.TableEntity.Style.DataCellStyle
				: this.TableEntity.Style.CellStyles.FirstOrDefault(style => style.Id == id);
		}

		foreach (var component in this.CadTableComponentTemplates)
		{
			component.Build(builder, this.TableEntity.Style);
		}

		foreach (var handle in this.FieldHandles)
		{
			if (builder.TryGetCadObject<Field>(handle, out var field)) this.TableEntity.Content.FieldReferences.Add(field);
		}

		this.CellStyleTemplate?.Build(builder);
	}
}
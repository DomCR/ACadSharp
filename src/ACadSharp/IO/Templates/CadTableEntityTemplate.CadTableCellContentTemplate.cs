using ACadSharp.Entities;
using ACadSharp.Tables;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal partial class CadTableEntityTemplate
{
	internal class CadTableCellContentTemplate : ICadTemplate
	{
		public ulong? BlockRecordHandle { get; set; }

		public CadValueTemplate CadValueTemplate { get; set; }

		public TableEntity.CellContent Content { get; }

		public ulong? FieldHandle { get; set; }

		public List<CadTableAttributeTemplate> AttTemplates { get; } = new();

		public CadTableCellContentTemplate(TableEntity.CellContent content)
		{
			this.Content = content;
		}

		public void Build(CadDocumentBuilder builder)
		{
			this.CadValueTemplate?.Build(builder);

			//A block content keeps its block record as the value, as a content built from a block record does
			if (builder.TryGetCadObject<BlockRecord>(this.BlockRecordHandle, out var block))
			{
				this.Content.CadValue.SetValue(block);
			}

			foreach (var att in this.AttTemplates)
			{
				att.Build(builder);
			}
		}
	}
}
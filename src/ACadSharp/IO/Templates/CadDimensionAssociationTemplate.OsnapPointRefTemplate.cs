using ACadSharp.Objects;
using System.Collections.Generic;

namespace ACadSharp.IO.Templates;

internal partial class CadDimensionAssociationTemplate
{
	public class OsnapPointRefTemplate : ICadTemplate
	{
		public List<ulong> ObjectHandles { get; } = new();

		public List<ulong> IntersectionHandles { get; } = new();

		public OsnapPointRefTemplate LastPointRef { get; set; }

		/// <summary>A part with an unknown layout was met while reading.</summary>
		public bool Unknown { get; set; }

		/// <summary>A referenced object is not in the document (set when built, nested references included).</summary>
		public bool Unresolved { get; private set; }

		public DimensionAssociation.OsnapPointRef OsnapPointRef { get; set; }

		public OsnapPointRefTemplate(DimensionAssociation.OsnapPointRef pointRef)
		{
			OsnapPointRef = pointRef;
		}

		public void Build(CadDocumentBuilder builder)
		{
			this.OsnapPointRef.MainObjects.Clear();
			foreach (ulong handle in this.ObjectHandles)
			{
				if (builder.TryGetCadObject<CadObject>(handle, out var obj))
				{
					this.OsnapPointRef.MainObjects.Add(obj);
				}
				else
				{
					this.Unresolved = true;
				}
			}

			this.OsnapPointRef.IntersectionObjects.Clear();
			foreach (ulong handle in this.IntersectionHandles)
			{
				if (builder.TryGetCadObject<CadObject>(handle, out var obj))
				{
					this.OsnapPointRef.IntersectionObjects.Add(obj);
				}
				else
				{
					this.Unresolved = true;
				}
			}

			if (this.LastPointRef != null)
			{
				this.OsnapPointRef.LastPointRef = this.LastPointRef.OsnapPointRef;
				this.LastPointRef.Build(builder);
				this.Unresolved |= this.LastPointRef.Unresolved;
			}
		}
	}
}
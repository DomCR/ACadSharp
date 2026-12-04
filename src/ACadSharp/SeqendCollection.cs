using ACadSharp.Entities;
using System;
using System.Linq;

namespace ACadSharp;

/// <summary>
/// Represents a collection of <see cref="CadObject"/> ended by a <see cref="Entities.Seqend"/> entity.
/// </summary>
/// <typeparam name="T"></typeparam>
public class SeqendCollection<T> : CadObjectCollection<T>, ISeqendCollection
	where T : CadObject
{
	public event EventHandler<CollectionChangedEventArgs> OnSeqendAdded;

	public event EventHandler<CollectionChangedEventArgs> OnSeqendRemoved;

	/// <summary>
	/// Sequence end entity for dxf.
	/// </summary>
	public Seqend Seqend
	{
		get
		{
			if (this._entries.Any())
				return this._seqend;
			else
				return null;
		}
		internal set
		{
			if (ReferenceEquals(this._seqend, value))
			{
				return;
			}

			bool hasEntries = this._entries.Any();
			if (hasEntries)
			{
				this.OnSeqendRemoved?.Invoke(this, new CollectionChangedEventArgs(this._seqend));
			}

			this._seqend = value;
			this._seqend.Owner = this.Owner;

			if (hasEntries)
			{
				this.OnSeqendAdded?.Invoke(this, new CollectionChangedEventArgs(this._seqend));
			}
		}
	}

	private Seqend _seqend;

	public SeqendCollection(CadObject owner) : base(owner)
	{
		this._seqend = new Seqend(owner);
	}

	/// <inheritdoc/>
	public override void Add(T item)
	{
		bool addSeqend = false;
		if (!this._entries.Any())
		{
			addSeqend = true;
		}

		base.Add(item);

		// The add could fail due an Exception
		if (addSeqend && this._entries.Any())
		{
			this.OnSeqendAdded?.Invoke(this, new CollectionChangedEventArgs(this._seqend));
		}
	}

	/// <inheritdoc/>
	public override bool Remove(T item)
	{
		if (!base.Remove(item))
			return false;

		//The seqend only leaves with the last entry
		if (!this._entries.Any())
		{
			this.OnSeqendRemoved?.Invoke(this, new CollectionChangedEventArgs(this._seqend));
		}

		return true;
	}
}

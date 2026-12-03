using System;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Tuple : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	private readonly IDataModel dataModel;

	public ArrayRunTupleSegment Model { get; }

	public int Source { get; }

	public int Position { get; }

	public int Length { get; }

	public Tuple(IDataModel dataModel, ArrayRunTupleSegment model, int source, int position)
	{
		this.dataModel = dataModel;
		Model = model;
		Source = source;
		Position = position;
		Length = model.Length;
	}

	public override string ToString()
	{
		return Model.ToText(dataModel, Source);
	}

	public bool Equals(IDataFormat other)
	{
		return ToString() == other.ToString();
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}

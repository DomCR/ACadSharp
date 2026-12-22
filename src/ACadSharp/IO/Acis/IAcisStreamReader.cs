using ACadSharp.Acis;

namespace ACadSharp.IO.Acis;

internal interface IAcisStreamReader
{
	double ReadDouble();

	int ReadEntityReferenceIndex();

	string ReadEntityType();

	void ReadHeader(AcisHeader header);

	int ReadInt32();
	void ReadListTerminator();
	string ReadString();
}
using System.Text;

namespace GodotMmd.Core.IO;

public sealed class MmdBinaryReader : IDisposable
{
    private readonly BinaryReader _reader;
    private readonly long _maximumBytes;

    public MmdBinaryReader(Stream stream, long maximumBytes = 1L << 30)
    {
        if (!stream.CanRead)
            throw new ArgumentException("The MMD stream must be readable.", nameof(stream));
        if (stream.CanSeek && stream.Length > maximumBytes)
            throw new MmdFormatException($"MMD file exceeds the {maximumBytes} byte limit.");

        _maximumBytes = maximumBytes;
        _reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
    }

    public long Position => _reader.BaseStream.CanSeek ? _reader.BaseStream.Position : -1;
    public byte ReadByte(string section) => Read(section, _reader.ReadByte);
    public sbyte ReadSByte(string section) => Read(section, _reader.ReadSByte);
    public ushort ReadUInt16(string section) => Read(section, _reader.ReadUInt16);
    public short ReadInt16(string section) => Read(section, _reader.ReadInt16);
    public uint ReadUInt32(string section) => Read(section, _reader.ReadUInt32);
    public int ReadInt32(string section) => Read(section, _reader.ReadInt32);
    public float ReadSingle(string section) => Read(section, _reader.ReadSingle);

    public byte[] ReadBytesExact(int count, string section)
    {
        if (count < 0 || count > _maximumBytes)
            throw new MmdFormatException($"Invalid byte count {count} in {section}.");
        try
        {
            var bytes = _reader.ReadBytes(count);
            if (bytes.Length != count)
                throw new EndOfStreamException();
            return bytes;
        }
        catch (EndOfStreamException exception)
        {
            throw new MmdFormatException($"Unexpected end of file while reading {section} at byte {Position}.", exception);
        }
    }

    public string ReadLengthPrefixedString(Encoding encoding, int maximumBytes, string section)
    {
        var length = ReadInt32($"{section} length");
        if (length < 0 || length > maximumBytes)
            throw new MmdFormatException($"Invalid string length {length} in {section}.");
        return encoding.GetString(ReadBytesExact(length, section));
    }

    public int ReadCount(string section, int maximum)
    {
        var count = ReadInt32(section);
        if (count < 0 || count > maximum)
            throw new MmdFormatException($"Invalid {section} count {count}; limit is {maximum}.");
        return count;
    }

    public void Dispose() => _reader.Dispose();

    private T Read<T>(string section, Func<T> operation)
    {
        try
        {
            return operation();
        }
        catch (EndOfStreamException exception)
        {
            throw new MmdFormatException($"Unexpected end of file while reading {section} at byte {Position}.", exception);
        }
    }
}

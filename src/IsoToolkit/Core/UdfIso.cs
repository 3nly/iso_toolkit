using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace IsoToolkit.Core
{
    /// <summary>One contiguous extent of a file inside the UDF partition.</summary>
    internal sealed class IsoFileExtent
    {
        public long Length;
        public long LogicalBlock; // partition-relative
        public int Kind;          // 0 = recorded data, 1/2 = allocated/not recorded (reads as zeros)
    }

    /// <summary>A file or directory read from a UDF image.</summary>
    public sealed class IsoNode
    {
        public string Name { get; internal set; }
        public bool IsDirectory { get; internal set; }
        public long Size { get; internal set; }
        public List<IsoNode> Children { get; internal set; }

        internal List<IsoFileExtent> Extents;
        internal byte[] EmbeddedData;

        /// <summary>Finds a child by path relative to this directory ("sources/install.wim").</summary>
        public IsoNode Find(string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath)) return this;
            IsoNode current = this;
            foreach (var part in relativePath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!current.IsDirectory || current.Children == null) return null;
                current = current.Children.FirstOrDefault(c => string.Equals(c.Name, part, StringComparison.OrdinalIgnoreCase));
                if (current == null) return null;
            }
            return current;
        }
    }

    /// <summary>
    /// Minimal read-only UDF 1.02 (ECMA-167) reader sufficient for Windows 10/11
    /// installation media produced by oscdimg. It reads the file system directly
    /// from the ISO file: no virtual disk driver, no mounting, no elevation and no
    /// third-party tools. Supports files larger than 4 GB, short_ad / long_ad /
    /// embedded allocation descriptors and continuation extents.
    /// </summary>
    public sealed class UdfIsoReader : IDisposable
    {
        private const int BlockSize = 2048;
        private const int SectorAnchor = 256;

        private readonly FileStream _fs;
        private readonly object _gate = new object();
        private long _partitionStartBlock;
        private long _partitionLength;

        public string VolumeLabel { get; private set; }
        public IsoNode Root { get; private set; }
        public long TotalSize { get; private set; }
        public int FileCount { get; private set; }

        public UdfIsoReader(string isoPath)
        {
            _fs = new FileStream(isoPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            try
            {
                ParseVolume();
                Root = new IsoNode { Name = "", IsDirectory = true, Children = ReadDirectory(ReadFileEntry(ReadRootIcb())) };
                CountFiles(Root);
            }
            catch
            {
                _fs.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            _fs.Dispose();
        }

        // ------------------------------------------------------------------ low level I/O
        private byte[] ReadBlocks(long lba, int count)
        {
            long offset = lba * BlockSize;
            long length = (long)count * BlockSize;
            if (lba < 0 || offset + length > _fs.Length)
                throw new InvalidDataException("UDF structure points outside the image (block " + lba + ", count " + count + ").");
            var buffer = new byte[length];
            lock (_gate)
            {
                _fs.Seek(offset, SeekOrigin.Begin);
                int read = 0;
                while (read < buffer.Length)
                {
                    int n = _fs.Read(buffer, read, buffer.Length - read);
                    if (n <= 0) throw new EndOfStreamException("Unexpected end of ISO while reading.");
                    read += n;
                }
            }
            return buffer;
        }

        private byte[] ReadBlock(long lba) { return ReadBlocks(lba, 1); }

        private void ReadBlocksInto(long lba, byte[] buffer, int offset, int count)
        {
            long fileOffset = lba * BlockSize;
            if (lba < 0 || fileOffset + count > _fs.Length)
                throw new InvalidDataException("UDF extent points outside the image (block " + lba + ", bytes " + count + ").");
            lock (_gate)
            {
                _fs.Seek(fileOffset, SeekOrigin.Begin);
                int read = 0;
                while (read < count)
                {
                    int n = _fs.Read(buffer, offset + read, count - read);
                    if (n <= 0) throw new EndOfStreamException("Unexpected end of ISO while reading.");
                    read += n;
                }
            }
        }

        // ------------------------------------------------------------------ tag helpers
        private static int U16(byte[] b, int o) { return b[o] | (b[o + 1] << 8); }
        private static int I32(byte[] b, int o) { return b[o] | (b[o + 1] << 8) | (b[o + 2] << 16) | (b[o + 3] << 24); }
        private static long I64(byte[] b, int o) { return (long)((uint)I32(b, o)) | ((long)I32(b, o + 4) << 32); }
        private static int TagId(byte[] b, int o) { return U16(b, o); }

        private static string DecodeDString(byte[] b, int offset, int length)
        {
            if (length <= 0) return string.Empty;
            int compId = b[offset];
            if (compId == 16)
            {
                var sb = new StringBuilder();
                for (int i = 1; i + 1 < length; i += 2)
                {
                    int ch = (b[offset + i] << 8) | b[offset + i + 1];
                    if (ch == 0) break;
                    sb.Append((char)ch);
                }
                return sb.ToString().Trim();
            }
            var s = new StringBuilder();
            for (int i = 1; i < length; i++)
            {
                if (b[offset + i] == 0) break;
                s.Append((char)b[offset + i]);
            }
            return s.ToString().Trim();
        }

        // ------------------------------------------------------------------ volume structure
        private sealed class PartitionInfo { public int Number; public long Start; public long Length; }
        private byte[] _lvd;
        private PartitionInfo _partition;

        private void ParseVolume()
        {
            byte[] avdp = ReadBlock(SectorAnchor);
            if (TagId(avdp, 0) != 2)
                throw new InvalidDataException("The ISO has no UDF Anchor Volume Descriptor Pointer at sector 256. Only UDF images (standard for Windows 10/11 media) are supported.");

            int vdsLen = I32(avdp, 16);
            long vdsLoc = (uint)I32(avdp, 20);
            int blocks = Math.Min(Math.Max(vdsLen / BlockSize, 1), 1024);
            byte[] vds = ReadBlocks(vdsLoc, blocks);

            PartitionInfo firstPartition = null;
            for (int i = 0; i < blocks; i++)
            {
                int o = i * BlockSize;
                int tag = TagId(vds, o);
                if (tag == 1) // Primary Volume Descriptor
                {
                    VolumeLabel = DecodeDString(vds, o + 24, 32);
                }
                else if (tag == 5) // Partition Descriptor
                {
                    var p = new PartitionInfo
                    {
                        Number = U16(vds, o + 22),
                        Start = (uint)I32(vds, o + 188),
                        Length = (uint)I32(vds, o + 192)
                    };
                    if (firstPartition == null) firstPartition = p;
                }
                else if (tag == 6) // Logical Volume Descriptor
                {
                    _lvd = new byte[BlockSize];
                    Buffer.BlockCopy(vds, o, _lvd, 0, BlockSize);
                }
                else if (tag == 8) // Terminating Descriptor
                {
                    break;
                }
            }

            if (_lvd == null) throw new InvalidDataException("UDF Logical Volume Descriptor not found.");
            int logicalBlockSize = I32(_lvd, 212);
            if (logicalBlockSize != BlockSize)
                throw new NotSupportedException("Unsupported UDF logical block size " + logicalBlockSize + " (expected 2048).");

            int mapLen = I32(_lvd, 264);
            int mapCount = I32(_lvd, 268);
            int partitionNumber = -1;
            int pos = 440;
            int end = Math.Min(440 + mapLen, _lvd.Length);
            int seen = 0;
            while (pos + 2 <= end && seen < mapCount)
            {
                int type = _lvd[pos];
                int len = _lvd[pos + 1];
                if (len <= 0) break;
                if (type == 1 && pos + 6 <= end) partitionNumber = U16(_lvd, pos + 4);
                else throw new NotSupportedException("Unsupported UDF partition map type " + type + " (only physical partition maps are supported).");
                pos += len;
                seen++;
            }
            if (partitionNumber < 0) throw new InvalidDataException("UDF logical volume has no physical partition map.");

            // The LVD stores the partition reference in the FSD long_ad. The single physical
            // partition in UDF bridge images has partition number 0 (relative) or the number
            // from the descriptor; accept either by matching the partition number when present.
            _partition = null;
            // Re-scan for the partition descriptor that matches the map's partition number, if any.
            for (int i = 0; i < blocks; i++)
            {
                int o = i * BlockSize;
                if (TagId(vds, o) == 5 && U16(vds, o + 22) == partitionNumber)
                {
                    _partition = new PartitionInfo { Number = partitionNumber, Start = (uint)I32(vds, o + 188), Length = (uint)I32(vds, o + 192) };
                    break;
                }
            }
            if (_partition == null) _partition = firstPartition;
            if (_partition == null || _partition.Length <= 0) throw new InvalidDataException("UDF partition descriptor not found.");
            _partitionStartBlock = _partition.Start;
            _partitionLength = _partition.Length;
        }

        private long ReadRootIcb()
        {
            long fsdBlock = (uint)I32(_lvd, 252);
            byte[] fsd = ReadBlock(_partitionStartBlock + fsdBlock);
            if (TagId(fsd, 0) != 256) throw new InvalidDataException("UDF File Set Descriptor not found.");
            // RootDirectoryICB long_ad at offset 400
            return (uint)I32(fsd, 404);
        }

        // ------------------------------------------------------------------ file entries
        private sealed class FileEntryInfo
        {
            public int FileType;
            public long Size;
            public List<IsoFileExtent> Extents;
            public byte[] Embedded;
        }

        private sealed class LongAd
        {
            public long Length; // includes type bits masked off
            public int Type;
            public long LogicalBlock;
            public int Partition;
        }

        private static LongAd ParseLongAd(byte[] b, int o)
        {
            uint raw = (uint)I32(b, o);
            return new LongAd
            {
                Length = raw & 0x3FFFFFFF,
                Type = (int)(raw >> 30),
                LogicalBlock = (uint)I32(b, o + 4),
                Partition = U16(b, o + 8)
            };
        }

        private FileEntryInfo ReadFileEntry(long block)
        {
            byte[] d = ReadBlock(_partitionStartBlock + block);
            int tag = TagId(d, 0);
            if (tag != 261 && tag != 266)
                throw new InvalidDataException("Unexpected UDF File Entry tag " + tag + " at block " + block + ".");

            int fileType = d[16 + 11];
            int flags = U16(d, 34);
            int adType = flags & 7;
            long infoLength = I64(d, 56);
            int lEa, lAd, baseOff;
            if (tag == 261) { lEa = I32(d, 168); lAd = I32(d, 172); baseOff = 176; }
            else { lEa = I32(d, 208); lAd = I32(d, 212); baseOff = 216; }

            int needed = baseOff + lEa + lAd;
            if (needed > d.Length && adType != 3)
            {
                int blocksNeeded = (needed + BlockSize - 1) / BlockSize;
                d = ReadBlocks(_partitionStartBlock + block, blocksNeeded);
            }
            if (needed > d.Length)
                throw new InvalidDataException("UDF File Entry at block " + block + " is truncated.");

            var info = new FileEntryInfo { FileType = fileType, Size = infoLength };
            int adStart = baseOff + lEa;
            if (adType == 3)
            {
                int len = (int)Math.Min(lAd, infoLength);
                info.Embedded = new byte[len];
                Buffer.BlockCopy(d, adStart, info.Embedded, 0, len);
            }
            else
            {
                var extents = new List<IsoFileExtent>();
                CollectExtents(d, adStart, lAd, adType, extents, 0);
                info.Extents = extents;
            }
            return info;
        }

        private void CollectExtents(byte[] buffer, int offset, int length, int adType, List<IsoFileExtent> extents, int depth)
        {
            if (depth > 8) throw new InvalidDataException("UDF allocation extent chain too deep.");
            int stride;
            if (adType == 0) stride = 8;       // short_ad
            else if (adType == 1) stride = 16; // long_ad
            else throw new NotSupportedException("Unsupported UDF allocation descriptor type " + adType + ".");

            int end = Math.Min(offset + length, buffer.Length);
            for (int p = offset; p + stride <= end; p += stride)
            {
                uint raw = (uint)I32(buffer, p);
                long len = raw & 0x3FFFFFFF;
                int type = (int)(raw >> 30);
                long lb = (uint)I32(buffer, p + 4);
                if (len == 0) continue;

                if (type == 3)
                {
                    // Continuation: the extent holds an Allocation Extent Descriptor (tag 258).
                    int blocksNeeded = (int)((len + BlockSize - 1) / BlockSize);
                    byte[] aed = ReadBlocks(_partitionStartBlock + lb, blocksNeeded);
                    if (TagId(aed, 0) != 258)
                        throw new InvalidDataException("UDF allocation extent descriptor not found at block " + lb + ".");
                    int lAds = I32(aed, 20);
                    CollectExtents(aed, 24, lAds, adType, extents, depth + 1);
                }
                else
                {
                    extents.Add(new IsoFileExtent { Length = len, Kind = type == 0 ? 0 : type, LogicalBlock = lb });
                }
            }
        }

        private byte[] ReadFileData(FileEntryInfo fe)
        {
            if (fe.Embedded != null) return fe.Embedded;
            long size = fe.Size;
            if (size > int.MaxValue) throw new InvalidDataException("File too large for in-memory read.");
            byte[] data = new byte[size];
            int written = 0;
            foreach (var ex in fe.Extents)
            {
                if (written >= size) break;
                int take = (int)Math.Min(ex.Length, size - written);
                if (ex.Kind == 0) ReadBlocksInto(_partitionStartBlock + ex.LogicalBlock, data, written, take);
                written += take;
            }
            if (written < size) throw new InvalidDataException("UDF file is shorter than its recorded size.");
            return data;
        }

        // ------------------------------------------------------------------ directories
        private List<IsoNode> ReadDirectory(FileEntryInfo dirFe)
        {
            var result = new List<IsoNode>();
            byte[] data = ReadFileData(dirFe);
            int p = 0;
            while (p + 38 <= data.Length)
            {
                if (TagId(data, p) != 257) break; // File Identifier Descriptor
                int fchar = data[p + 18];
                int lfi = data[p + 19];
                long icbBlock = (uint)I32(data, p + 24);
                int liu = U16(data, p + 36);
                int nameStart = p + 38 + liu;
                if (nameStart + lfi > data.Length) break;
                int total = (38 + liu + lfi + 3) & ~3;

                bool deleted = (fchar & 0x04) != 0;
                bool isParent = (fchar & 0x08) != 0;
                bool isDir = (fchar & 0x02) != 0;

                if (!deleted && !isParent && lfi > 0)
                {
                    string name = DecodeOstaName(data, nameStart, lfi);
                    if (!string.IsNullOrEmpty(name))
                    {
                        var node = new IsoNode { Name = name, IsDirectory = isDir };
                        var fe = ReadFileEntry(icbBlock);
                        if (isDir)
                        {
                            node.Children = ReadDirectory(fe);
                        }
                        else
                        {
                            node.Size = fe.Size;
                            node.Extents = fe.Extents;
                            node.EmbeddedData = fe.Embedded;
                        }
                        result.Add(node);
                    }
                }
                p += total;
            }
            return result;
        }

        private static string DecodeOstaName(byte[] data, int offset, int length)
        {
            int compId = data[offset];
            var sb = new StringBuilder();
            if (compId == 16)
            {
                for (int i = 1; i + 1 < length; i += 2)
                    sb.Append((char)((data[offset + i] << 8) | data[offset + i + 1]));
            }
            else
            {
                for (int i = 1; i < length; i++)
                    sb.Append((char)data[offset + i]);
            }
            return sb.ToString().TrimEnd('\0');
        }

        private void CountFiles(IsoNode node)
        {
            if (node.IsDirectory)
            {
                if (node.Children != null)
                    foreach (var c in node.Children) CountFiles(c);
            }
            else
            {
                FileCount++;
                TotalSize += node.Size;
            }
        }

        // ------------------------------------------------------------------ public file access
        /// <summary>All files with their relative path (forward slashes), sorted by path.</summary>
        public List<KeyValuePair<string, IsoNode>> EnumerateFiles()
        {
            var list = new List<KeyValuePair<string, IsoNode>>();
            Walk(Root, "", list);
            return list.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void Walk(IsoNode dir, string prefix, List<KeyValuePair<string, IsoNode>> list)
        {
            foreach (var c in dir.Children)
            {
                string rel = prefix.Length == 0 ? c.Name : prefix + "/" + c.Name;
                if (c.IsDirectory) Walk(c, rel, list);
                else list.Add(new KeyValuePair<string, IsoNode>(rel, c));
            }
        }

        /// <summary>Streams a file's content to dest without loading it into memory.</summary>
        public void CopyFileTo(IsoNode file, Stream dest, Action<long> onBytes, CancellationToken ct)
        {
            CopyFileTo(file, dest, onBytes, ct, long.MaxValue);
        }

        /// <summary>Streams at most maxBytes of a file's content to dest without loading it into memory.</summary>
        public void CopyFileTo(IsoNode file, Stream dest, Action<long> onBytes, CancellationToken ct, long maxBytes)
        {
            if (file.IsDirectory) throw new InvalidOperationException("Cannot copy a directory node.");
            long remaining = Math.Min(file.Size, Math.Max(0, maxBytes));
            if (file.EmbeddedData != null)
            {
                int len = (int)Math.Min(file.EmbeddedData.Length, remaining);
                dest.Write(file.EmbeddedData, 0, len);
                if (onBytes != null) onBytes(len);
                return;
            }
            const int chunkBlocks = 512; // 1 MB
            byte[] buffer = new byte[chunkBlocks * BlockSize];
            foreach (var ex in file.Extents)
            {
                if (remaining <= 0) break;
                long take = Math.Min(ex.Length, remaining);
                if (ex.Kind == 0)
                {
                    long done = 0;
                    while (done < take)
                    {
                        ct.ThrowIfCancellationRequested();
                        int size = (int)Math.Min((long)buffer.Length, take - done);
                        // Reads may be unaligned in theory; UDF extents from oscdimg are block aligned.
                        if (size % BlockSize == 0 && (done % BlockSize) == 0)
                        {
                            ReadBlocksInto(_partitionStartBlock + ex.LogicalBlock + done / BlockSize, buffer, 0, size);
                        }
                        else
                        {
                            // Fallback for unaligned reads.
                            long fileOffset = (_partitionStartBlock + ex.LogicalBlock) * BlockSize + done;
                            lock (_gate)
                            {
                                _fs.Seek(fileOffset, SeekOrigin.Begin);
                                int read = 0;
                                while (read < size)
                                {
                                    int n = _fs.Read(buffer, read, size - read);
                                    if (n <= 0) throw new EndOfStreamException("Unexpected end of ISO while reading file data.");
                                    read += n;
                                }
                            }
                        }
                        dest.Write(buffer, 0, size);
                        done += size;
                        if (onBytes != null) onBytes(size);
                    }
                }
                else
                {
                    // Allocated but not recorded: reads as zeros.
                    Array.Clear(buffer, 0, buffer.Length);
                    long done = 0;
                    while (done < take)
                    {
                        ct.ThrowIfCancellationRequested();
                        int size = (int)Math.Min((long)buffer.Length, take - done);
                        dest.Write(buffer, 0, size);
                        done += size;
                        if (onBytes != null) onBytes(size);
                    }
                }
                remaining -= take;
            }
            if (remaining > 0) throw new InvalidDataException("UDF file '" + file.Name + "' is shorter than its recorded size (" + remaining + " bytes missing).");
        }

        public byte[] ReadAllBytes(IsoNode file)
        {
            using (var ms = new MemoryStream())
            {
                CopyFileTo(file, ms, null, CancellationToken.None);
                return ms.ToArray();
            }
        }
    }
}

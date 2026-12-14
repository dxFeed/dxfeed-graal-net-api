// <copyright file="InstrumentProfileReaderStreamTest.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.IO.Compression;
using System.Text;
using DxFeed.Graal.Net.Ipf;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileReaderStreamTest
{
    private static readonly string TestIpf = Path.Combine(TestContext.CurrentContext.TestDirectory, "ipf.txt");

    private static readonly string SampleIpf =
        Path.Combine(TestContext.CurrentContext.TestDirectory, "Ipf", "Data", "writer-sample.ipf");

    public enum Compression
    {
        None,
        Gzip,
        Zip,
    }

    private static IEnumerable<TestCaseData> Files() =>
        from file in new[] { TestIpf, SampleIpf }
        from compression in new[] { Compression.None, Compression.Gzip, Compression.Zip }
        select new TestCaseData(file, compression).SetArgDisplayNames(Path.GetFileName(file), compression.ToString());

    [TestCaseSource(nameof(Files))]
    public void ReadReturnsWhatReadFromFileReturns(string file, Compression compression)
    {
        var expected = new InstrumentProfileReader().ReadFromFile(file);
        var data = Compress(File.ReadAllBytes(file), compression);

        var reader = new InstrumentProfileReader();
        using var stream = new MemoryStream(data);
        var profiles = reader.Read(stream);

        var withAddress = new InstrumentProfileReader();
        using var other = new MemoryStream(data);
        var profilesWithAddress = withAddress.Read(other, "test-stream");

        Assert.Multiple(() =>
        {
            Assert.That(expected, Is.Not.Empty);
            Assert.That(profiles, Is.EqualTo(expected));
            Assert.That(reader.WasComplete(), Is.True);
            Assert.That(profilesWithAddress, Is.EqualTo(expected));
            Assert.That(withAddress.WasComplete(), Is.True);
        });
    }

    [Test]
    public void ReadStartsAtThePositionOfTheStreamAndLeavesItOpen()
    {
        var expected = new InstrumentProfileReader().ReadFromFile(TestIpf);
        var prefix = Encoding.ASCII.GetBytes("not a profile\n");
        using var stream = new MemoryStream();
        stream.Write(prefix, 0, prefix.Length);
        var data = File.ReadAllBytes(TestIpf);
        stream.Write(data, 0, data.Length);
        stream.Position = prefix.Length;

        var profiles = new InstrumentProfileReader().Read(stream);

        Assert.Multiple(() =>
        {
            Assert.That(profiles, Is.EqualTo(expected));
            Assert.That(stream.CanRead, Is.True);
            Assert.That(stream.Position, Is.EqualTo(stream.Length));
        });
    }

    [Test]
    public void ReadReadsAStreamThatCannotSeek()
    {
        var expected = new InstrumentProfileReader().ReadFromFile(TestIpf);
        using var stream = new ForwardOnlyStream(Compress(File.ReadAllBytes(TestIpf), Compression.Gzip));

        Assert.That(new InstrumentProfileReader().Read(stream), Is.EqualTo(expected));
    }

    [Test]
    public void ReadOfDataWithoutTheCompleteTagIsNotComplete()
    {
        var text = File.ReadAllText(TestIpf).Replace("##COMPLETE", string.Empty);
        var reader = new InstrumentProfileReader();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));

        var profiles = reader.Read(stream, "incomplete-stream");

        Assert.Multiple(() =>
        {
            Assert.That(profiles, Has.Count.EqualTo(31));
            Assert.That(reader.WasComplete(), Is.False);
        });
    }

    [Test]
    public void ReadOfAnEmptyStreamReturnsNoProfiles()
    {
        using var stream = new MemoryStream();
        Assert.That(new InstrumentProfileReader().Read(stream), Is.Empty);
    }

    [Test]
    public void ReadRejectsAStreamLongerThan2GbBeforeReadingIt()
    {
        using var stream = new HugeStream();
        var exception = Assert.Throws<ArgumentException>(() => new InstrumentProfileReader().Read(stream));
        Assert.That(exception!.ParamName, Is.EqualTo("stream"));
    }

    [Test]
    public void ReadChecksItsArguments()
    {
        var reader = new InstrumentProfileReader();
        using var stream = new MemoryStream(File.ReadAllBytes(TestIpf));
        using var unreadable = new HugeStream(canRead: false);

        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => reader.Read(null!));
            Assert.Throws<ArgumentNullException>(() => reader.Read(null!, "address"));
            Assert.Throws<ArgumentNullException>(() => reader.Read(stream, null!));
            Assert.Throws<ArgumentException>(() => reader.Read(unreadable));
            Assert.That(stream.Position, Is.Zero);
        });
    }

    private static byte[] Compress(byte[] data, Compression compression)
    {
        using var result = new MemoryStream();
        switch (compression)
        {
            case Compression.None:
                return data;
            case Compression.Gzip:
                using (var gzip = new GZipStream(result, CompressionMode.Compress, true))
                {
                    gzip.Write(data, 0, data.Length);
                }

                break;
            case Compression.Zip:
                using (var zip = new ZipArchive(result, ZipArchiveMode.Create, true))
                {
                    using var entry = zip.CreateEntry("profiles.ipf").Open();
                    entry.Write(data, 0, data.Length);
                }

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(compression), compression, null);
        }

        return result.ToArray();
    }

    /// <summary>
    /// A stream that can only be read forward, as a network stream.
    /// </summary>
    private sealed class ForwardOnlyStream : Stream
    {
        private readonly MemoryStream data;

        public ForwardOnlyStream(byte[] data) =>
            this.data = new MemoryStream(data);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        // A short read on each call, as a network stream may do.
        public override int Read(byte[] buffer, int offset, int count) =>
            data.Read(buffer, offset, Math.Min(count, 1000));

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    /// <summary>
    /// A seekable stream that claims 3 GB of data and fails if it is read.
    /// </summary>
    private sealed class HugeStream : Stream
    {
        private readonly bool canRead;

        public HugeStream(bool canRead = true) =>
            this.canRead = canRead;

        public override bool CanRead => canRead;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => 3L << 30;

        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("The stream must not be read.");

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

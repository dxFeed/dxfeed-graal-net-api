// <copyright file="InstrumentProfileWriterTests.cs" company="Devexperts LLC">
// Copyright © 2026 Devexperts LLC. All rights reserved.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// </copyright>

using System.IO.Compression;
using System.Text;
using DxFeed.Graal.Net.Ipf;
using DxFeed.Graal.Net.Native.ErrorHandling;
using DxFeed.Graal.Net.Utils;

namespace DxFeed.Graal.Net.Tests.Ipf;

[TestFixture]
public class InstrumentProfileWriterTests
{
    private static readonly string DataDir = Path.Combine(TestContext.CurrentContext.TestDirectory, "Ipf", "Data");

    // The profiles that the Java writer wrote to writer-sample-java.ipf, see writer-sample-java.jsh.
    private static readonly string SampleIpf = Path.Combine(DataDir, "writer-sample.ipf");
    private static readonly string JavaIpf = Path.Combine(DataDir, "writer-sample-java.ipf");

    private string tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "dxfeed-ipf-writer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown() =>
        Directory.Delete(tempDir, true);

    [Test]
    public void WriteToFile_WritesWhatTheJavaWriterWrites()
    {
        var file = Path.Combine(tempDir, "profiles.ipf");
        new InstrumentProfileWriter().WriteToFile(file, ReadSample());
        Assert.That(File.ReadAllBytes(file), Is.EqualTo(File.ReadAllBytes(JavaIpf)));
    }

    [Test]
    public void Write_WritesWhatTheJavaWriterWrites()
    {
        using var stream = new MemoryStream();
        new InstrumentProfileWriter().Write(stream, ReadSample());
        Assert.That(stream.ToArray(), Is.EqualTo(File.ReadAllBytes(JavaIpf)));
    }

    [TestCase("profiles.ipf.gz")]
    [TestCase("PROFILES.IPF.GZ")]
    public void WriteToFile_CompressesWithGzipByName(string name)
    {
        var file = Path.Combine(tempDir, name);
        var profiles = ReadSample();
        new InstrumentProfileWriter().WriteToFile(file, profiles);

        using (var gzip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
        {
            Assert.That(ReadAll(gzip), Is.EqualTo(File.ReadAllBytes(JavaIpf)));
        }

        Assert.That(new InstrumentProfileReader().ReadFromFile(file), Is.EqualTo(ReadJavaOutput()));
    }

    [TestCase("profiles.ipf.zip", "profiles.ipf")]
    [TestCase("Profiles.IPF.ZIP", "Profiles.IPF")]
    public void WriteToFile_WritesZipWithOneEntryByName(string name, string entryName)
    {
        var file = Path.Combine(tempDir, name);
        var profiles = ReadSample();
        new InstrumentProfileWriter().WriteToFile(file, profiles);

        using (var zip = ZipFile.OpenRead(file))
        {
            Assert.That(zip.Entries.Select(entry => entry.FullName), Is.EqualTo(new[] { entryName }));
            using var entry = zip.Entries[0].Open();
            Assert.That(ReadAll(entry), Is.EqualTo(File.ReadAllBytes(JavaIpf)));
        }

        Assert.That(new InstrumentProfileReader().ReadFromFile(file), Is.EqualTo(ReadJavaOutput()));
    }

    [Test]
    public void Write_NamesTheZipEntryWithoutTheDirectory()
    {
        using var stream = new MemoryStream();
        new InstrumentProfileWriter().Write(stream, "some/dir\\inner.ipf.zip", ReadSample());
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.That(zip.Entries.Select(entry => entry.FullName), Is.EqualTo(new[] { "inner.ipf" }));
    }

    [Test]
    public void Write_AppendsToTheStreamAndLeavesItOpen()
    {
        using var stream = new MemoryStream();
        stream.WriteByte((byte)'X');
        var writer = new InstrumentProfileWriter();
        writer.Write(stream, "profiles.ipf.gz", ReadSample());
        Assert.Multiple(() =>
        {
            Assert.That(stream.CanWrite, Is.True);
            Assert.That(stream.ToArray()[0], Is.EqualTo((byte)'X'));
            Assert.That(stream.ToArray()[1], Is.EqualTo(0x1F)); // The gzip magic number.
            Assert.That(stream.ToArray()[2], Is.EqualTo(0x8B));
        });
    }

    [Test]
    public void RoundTrip_KeepsAllFieldsCustomFieldsAndCharactersThatNeedEscaping()
    {
        var stock = new InstrumentProfile
        {
            Type = "STOCK",
            Symbol = "Q,\"R\"",
            Description = "Line one\r\nline two, \"quoted\" and more",
            LocalSymbol = "ЛОК",
            LocalDescription = "Описание — UTF-8 中文 \U0001F600",
            Country = "US",
            OPOL = "XNAS",
            ExchangeData = "data",
            Exchanges = "XNAS;XNYS",
            Currency = "USD",
            BaseCurrency = "EUR",
            CFI = "ESNTPR",
            ISIN = "US0378331005",
            SEDOL = "2046251",
            CUSIP = "037833100",
            ICB = 9572,
            SIC = 3571,
            Multiplier = 0.25,
            Product = "PRD",
            Underlying = "UND",
            SPC = 1.5,
            AdditionalUnderlyings = "A 1; B 2.5",
            MMY = "202612",
            Expiration = DayUtil.GetDayIdByYearMonthDay(20261218),
            LastTrade = DayUtil.GetDayIdByYearMonthDay(20261217),
            Strike = 123.456,
            OptionType = "STAN",
            ExpirationStyle = "Weeklys",
            SettlementStyle = "Close",
            PriceIncrements = "0.01 1; 0.05",
            TradingHours = "NASDAQ(name=NASDAQ;tz=America/New_York)",
        };
        stock.SetField("PLAIN", "value");
        stock.SetField("WITH,COMMA", "a,b");
        stock.SetField("QUOTES", "say \"hi\"");
        stock.SetField("LINES", "1\n2\r3");
        var other = new InstrumentProfile { Type = "STOCK", Symbol = "OTHER" };
        other.SetField("ONLY_HERE", "x");
        var removed = new InstrumentProfile { Type = "REMOVED", Symbol = "GONE" };
        var profiles = new List<InstrumentProfile> { stock, other, removed };

        var file = Path.Combine(tempDir, "round-trip.ipf");
        new InstrumentProfileWriter().WriteToFile(file, profiles);
        var read = new InstrumentProfileReader().ReadFromFile(file);

        Assert.That(read, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(read[0], Is.EqualTo(stock));
            Assert.That(read[0].Description, Is.EqualTo(stock.Description));
            Assert.That(read[0].LocalDescription, Is.EqualTo(stock.LocalDescription));
            Assert.That(read[0].GetField("WITH,COMMA"), Is.EqualTo("a,b"));
            Assert.That(read[0].GetField("QUOTES"), Is.EqualTo("say \"hi\""));
            Assert.That(read[0].GetField("LINES"), Is.EqualTo("1\n2\r3"));
            Assert.That(read[0].GetField("ONLY_HERE"), Is.Null.Or.Empty);
            Assert.That(read[1], Is.EqualTo(other));
            Assert.That(read[1].GetField("ONLY_HERE"), Is.EqualTo("x"));
            Assert.That(read[2], Is.EqualTo(removed));
        });
    }

    [Test]
    public void Write_OfNoProfilesWritesTheCompleteTagOnly()
    {
        using var stream = new MemoryStream();
        new InstrumentProfileWriter().Write(stream, new List<InstrumentProfile>());
        Assert.That(Encoding.UTF8.GetString(stream.ToArray()), Is.EqualTo("##COMPLETE\r\n"));
    }

    [Test]
    public void Write_LeavesTheProfilesUnchanged()
    {
        var profiles = ReadSample();
        var copies = profiles.Select(profile => new InstrumentProfile(profile)).ToList();
        new InstrumentProfileWriter().Write(new MemoryStream(), profiles);
        Assert.That(profiles, Is.EqualTo(copies));
    }

    [Test]
    public void WriteToFile_ToAMissingDirectoryThrows()
    {
        var file = Path.Combine(tempDir, "missing", "profiles.ipf");
        Assert.Throws<JavaException>(() => new InstrumentProfileWriter().WriteToFile(file, ReadSample()));
    }

    [Test]
    public void NullArgumentsAndElementsThrow()
    {
        var writer = new InstrumentProfileWriter();
        var profiles = new List<InstrumentProfile>();
        var file = Path.Combine(tempDir, "profiles.ipf");
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentNullException>(() => writer.WriteToFile(null!, profiles));
            Assert.Throws<ArgumentNullException>(() => writer.WriteToFile(file, null!));
            Assert.Throws<ArgumentNullException>(() => writer.Write(null!, profiles));
            Assert.Throws<ArgumentNullException>(() => writer.Write(new MemoryStream(), null!, profiles));
            Assert.Throws<ArgumentNullException>(() => writer.Write(new MemoryStream(), null!));
            Assert.Throws<ArgumentException>(() => writer.WriteToFile(file, new List<InstrumentProfile> { null! }));
            Assert.Throws<ArgumentException>(() => writer.Write(new MemoryStream(new byte[1], false), profiles));
        });
        Assert.That(File.Exists(file), Is.False);
    }

    private static List<InstrumentProfile> ReadSample() =>
        new InstrumentProfileReader().ReadFromFile(SampleIpf);

    // A REMOVED profile is written with its type and symbol only, so the profiles read back are the ones of the
    // Java output rather than of the sample.
    private static List<InstrumentProfile> ReadJavaOutput() =>
        new InstrumentProfileReader().ReadFromFile(JavaIpf);

    private static byte[] ReadAll(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}

using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Trysac.UnityAssetIntake.Editor.Tests
{
    public sealed class IntakeTests
    {
        private const string Folder = "Assets/AssetIntakeTests";
        private static readonly DateTimeOffset Now = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        private string _manifest;

        [SetUp]
        public void CreateAssets()
        {
            AssetDatabase.DeleteAsset(Folder);
            Directory.CreateDirectory(Folder);
            _manifest = Path.GetTempFileName();
            WriteTexture("wall.png");
            WriteTexture("floor.png");
            WriteTexture("wall_n.png");
            File.WriteAllText(Folder + "/crate.obj", "v 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nvn 0 0 1\nf 1/1/1 2/2/1 3/3/1\n");
            WriteWave("step.wav");
            AssetDatabase.Refresh();
            Edit("wall_n.png", t => t.textureType = TextureImporterType.NormalMap);
        }

        [TearDown]
        public void RemoveAssets()
        {
            File.Delete(_manifest);
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void FiveAssetsPassWithoutFindings()
        {
            WriteManifest(Texture("wall.png"), Texture("floor.png"), Texture("wall_n.png", true), Entry("crate.obj", "model"), Entry("step.wav", "audio"));
            var run = IntakeRunner.Run(_manifest, false, Now);
            Assert.That(run.Result.Findings.Select(f => f.Rule + " " + f.Subject), Is.Empty);
            Assert.That(run.Result.ExitCode, Is.Zero);
            Assert.That(run.Records.Count, Is.EqualTo(5));
        }

        [Test]
        public void UncompressedLargeTextureFails()
        {
            Edit("wall.png", t =>
            {
                t.maxTextureSize = 8192;
                t.textureCompression = TextureImporterCompression.Uncompressed;
            });
            WriteManifest(Texture("wall.png"));
            Assert.That(Errors(), Does.Contain("texture-size-uncompressed"));
        }

        [Test]
        public void NormalMapImportedAsColourFails()
        {
            Edit("wall_n.png", t => t.textureType = TextureImporterType.Default);
            WriteManifest(Texture("wall_n.png", true));
            Assert.That(Errors(), Does.Contain("normal-as-colour"));
        }

        [Test]
        public void PlatformOverrideIsMeasured()
        {
            Edit("wall.png", t => t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android",
                overridden = true,
                maxTextureSize = 4096,
                textureCompression = TextureImporterCompression.Uncompressed,
            }));
            WriteManifest(Texture("wall.png"));
            var run = IntakeRunner.Run(_manifest, false, Now);
            Assert.That(run.Result.Findings.Select(f => f.Subject), Has.Some.EndsWith("@Android"));
        }

        [Test]
        public void EditorAndMetaFileGiveTheSameFindings()
        {
            Edit("wall.png", t =>
            {
                t.isReadable = true;
                t.sRGBTexture = false;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 4096 });
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "iPhone", overridden = true, maxTextureSize = 4096 });
            });
            WriteManifest(Texture("wall.png"), Texture("wall_n.png", true), Entry("crate.obj", "model"), Entry("step.wav", "audio"));
            AssetDatabase.SaveAssets();
            var editor = IntakeRunner.Run(_manifest, false, Now).Result;
            var manifest = ManifestParser.Parse(File.ReadAllText(_manifest));
            var meta = Intake.Evaluate(manifest, new MetaSettingsSource(p => File.ReadAllText(p + ".meta")));
            Assert.That(editor.Findings.Select(f => f.Subject), Has.Some.EndsWith("@iOS"));
            Assert.That(ReportBuilder.Render(meta), Is.EqualTo(ReportBuilder.Render(editor)));
        }

        [Test]
        public void RenameNeedsTheOrderKeepsTheGuidAndAppliesOnce()
        {
            WriteTexture("bad name.png");
            WriteManifest(Texture("bad name.png"));
            var proposed = IntakeRunner.Run(_manifest, false, Now);
            var op = proposed.Result.Plan.Ops.Single();
            Assert.That(proposed.Result.Findings.Select(f => f.Rule), Does.Contain("name-has-space"));
            Assert.That(AssetDatabase.AssetPathExists(op.From), Is.True);
            var guid = AssetDatabase.AssetPathToGUID(op.From);

            Assert.That(IntakeRunner.Run(_manifest, true, Now).Renamed, Is.EqualTo(1));
            Assert.That(AssetDatabase.AssetPathExists(op.From), Is.False);
            Assert.That(AssetDatabase.AssetPathToGUID(op.To), Is.EqualTo(guid));
            Assert.That(IntakeRunner.Run(_manifest, true, Now).Renamed, Is.Zero);
        }

        [Test]
        public void CheckingChangesNoMetaFile()
        {
            WriteManifest(Texture("wall.png"), Entry("crate.obj", "model"));
            var before = File.ReadAllText(Folder + "/wall.png.meta");
            IntakeRunner.Run(_manifest, false, Now);
            Assert.That(File.ReadAllText(Folder + "/wall.png.meta"), Is.EqualTo(before));
        }

        [Test]
        public void MissingAssetIsNotMeasured()
        {
            WriteManifest(Texture("absent.png"));
            Assert.That(IntakeRunner.Run(_manifest, false, Now).Result.ExitCode, Is.EqualTo(3));
        }

        [Test]
        public void CommandWritesReportAndRecordsAndRefusesBadUsage()
        {
            WriteManifest(Texture("wall.png"));
            var report = Path.GetTempFileName();
            var records = Path.GetTempFileName();
            try
            {
                var args = new[] { "-intakeManifest", _manifest, "-intakeReport", report, "-intakeRecords", records };
                Assert.That(IntakeCommand.Execute(args, Now), Is.Zero);
                Assert.That(File.ReadAllText(report), Does.Contain("\"verdict\""));
                Assert.That(File.ReadAllText(records), Does.Contain("wall.png"));
            }
            finally
            {
                File.Delete(report);
                File.Delete(records);
            }

            LogAssert.Expect(LogType.Error, "usage: -intakeManifest FILE is required");
            Assert.That(IntakeCommand.Execute(new[] { "-batchmode" }, Now), Is.EqualTo(2));
        }

        private string[] Errors() => IntakeRunner.Run(_manifest, false, Now).Result.Findings.Select(f => f.Rule).ToArray();

        private static void Edit(string name, Action<TextureImporter> change)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Folder + "/" + name);
            change(importer);
            importer.SaveAndReimport();
        }

        private static void WriteTexture(string name)
        {
            var texture = new Texture2D(4, 4);
            File.WriteAllBytes(Folder + "/" + name, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private static void WriteWave(string name)
        {
            const int Samples = 800;
            using (var writer = new BinaryWriter(File.Create(Folder + "/" + name)))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + (Samples * 2));
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(8000);
                writer.Write(16000);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(Samples * 2);
                writer.Write(new byte[Samples * 2]);
            }
        }

        private static string Texture(string name, bool normal = false) =>
            Entry(name, "texture", normal ? ",\"normal_map\":true" : string.Empty);

        private static string Entry(string name, string type, string extra = "") =>
            "{\"path\":\"" + Folder + "/" + name + "\",\"type\":\"" + type + "\",\"origin\":\"in_engine\",\"plan\":\"none\","
            + "\"prompt_ref\":\"none\",\"license\":\"CC0-1.0\",\"source_url\":\"https://example.com/a\"" + extra + "}";

        private void WriteManifest(params string[] entries) => File.WriteAllText(
            _manifest,
            "{\"folders\":[\"" + Folder + "\"],\"limits\":{"
            + "\"texture\":{\"max_size\":2048,\"require_compression\":true,\"colour_space\":\"sRGB\",\"read_write\":false,"
            + "\"platforms\":{\"Android\":{\"max_size\":1024,\"require_compression\":true},\"iPhone\":{\"max_size\":1024}}},"
            + "\"model\":{\"scale\":1,\"read_write\":false},"
            + "\"audio\":{\"audio_load_type\":\"DecompressOnLoad\"}},"
            + "\"assets\":[" + string.Join(",", entries) + "]}");
    }
}

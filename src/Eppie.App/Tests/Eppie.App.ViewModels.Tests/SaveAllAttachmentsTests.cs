// ---------------------------------------------------------------------------- //
//                                                                              //
//   Copyright 2026 Eppie (https://eppie.io)                                    //
//                                                                              //
//   Licensed under the Apache License, Version 2.0 (the "License"),            //
//   you may not use this file except in compliance with the License.           //
//   You may obtain a copy of the License at                                    //
//                                                                              //
//       http://www.apache.org/licenses/LICENSE-2.0                             //
//                                                                              //
//   Unless required by applicable law or agreed to in writing, software        //
//   distributed under the License is distributed on an "AS IS" BASIS,          //
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.   //
//   See the License for the specific language governing permissions and        //
//   limitations under the License.                                             //
//                                                                              //
// ---------------------------------------------------------------------------- //

using CommunityToolkit.Mvvm.Input;
using Eppie.App.ViewModels.Services;
using Eppie.App.ViewModels.Tests.TestDoubles;
using NUnit.Framework;
using Tuvi.Core.Entities;

namespace Eppie.App.ViewModels.Tests
{
    [TestFixture]
    public sealed class SaveAllAttachmentsTests
    {
        private sealed class FakeFolder : IDestinationFolder
        {
            public Dictionary<string, byte[]> Files { get; } = new Dictionary<string, byte[]>();
            public string? FailingFile { get; set; }
            public string? FailingLookup { get; set; }
            public byte[]? FailingData { get; set; }
            public bool FailOnReplace { get; set; }

            public Task<bool> ItemExistsAsync(string fileName)
            {
                return fileName == FailingLookup ? throw new ArgumentException(fileName) : Task.FromResult(Files.ContainsKey(fileName));
            }

            public Task WriteNewFileAsync(string fileName, byte[] data)
            {
                if (fileName == FailingFile || data == FailingData || Files.ContainsKey(fileName))
                {
                    throw new IOException(fileName);
                }

                Files.Add(fileName, data);
                return Task.CompletedTask;
            }

            public Task ReplaceFileAsync(string sourceFileName, string fileName)
            {
                Files.Remove(sourceFileName, out var data);
                if (FailOnReplace)
                {
                    throw new IOException(fileName);
                }

                Assert.That(Files.ContainsKey(fileName), "The existing file should be kept until it is replaced");
                Files[fileName] = data!;
                return Task.CompletedTask;
            }
        }

        private sealed class FakeFileOperationProvider : IFileOperationProvider
        {
            public IDestinationFolder? Folder { get; set; }

            public Task<IDestinationFolder> SelectDestinationFolderAsync() => Task.FromResult(Folder!);

            public Task<IEnumerable<AttachedFileInfo>> LoadFilesAsync() => throw new NotImplementedException();
            public Task SaveToFileAsync(byte[] data, string fileName) => throw new NotImplementedException();
            public Task SaveToTempFileAndOpenAsync(byte[] data, string fileName) => throw new NotImplementedException();
        }

        private static readonly byte[] OldData = { 0 };
        private static readonly byte[] DataA = { 1 };
        private static readonly byte[] DataB = { 2, 2 };

        private FakeFolder _folder = new FakeFolder();
        private readonly TestMessageService _messages = new TestMessageService();
        private readonly RecorderErrorHandler _errors = new RecorderErrorHandler();

        [SetUp]
        public void SetUp()
        {
            _folder = new FakeFolder();
            _messages.ReplaceFilesDialogResult = false;
            _messages.FilesToReplace.Clear();
            _messages.NotSavedAttachments.Clear();
            _errors.Errors.Clear();
        }

        private async Task SaveAllAsync(IDestinationFolder? folder, params (string? Name, byte[] Data)[] attachments)
        {
            var viewModel = new MessagePageViewModel();
            viewModel.SetMessageService(_messages);
            viewModel.SetErrorHandler(_errors);

            foreach (var (name, data) in attachments)
            {
                viewModel.Attachments.Add(new Attachment { FileName = name, Data = data });
            }

            var command = (IAsyncRelayCommand)viewModel.SaveAllAttachmentsCommand;
            await command.ExecuteAsync(new FakeFileOperationProvider { Folder = folder }).ConfigureAwait(false);
        }

        [Test]
        public async Task SavesAllAttachmentsWithOriginalNames()
        {
            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = DataA, ["b.pdf"] = DataB }));
            Assert.That(_messages.FilesToReplace, Is.Empty);
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task DoesNothingWhenFolderSelectionIsCanceled()
        {
            await SaveAllAsync(null, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task KeepsExistingFilesWhenReplaceIsRejected()
        {
            _folder.Files["a.txt"] = OldData;

            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.FilesToReplace, Is.EqualTo(new[] { "a.txt" }));
            Assert.That(_folder.Files["a.txt"], Is.SameAs(OldData));
            Assert.That(_folder.Files["b.pdf"], Is.SameAs(DataB));
            Assert.That(_messages.NotSavedAttachments, Is.Empty, "Skipped files are not failures");
        }

        [Test]
        public async Task ReplacesExistingFilesWhenConfirmed()
        {
            _folder.Files["a.txt"] = OldData;
            _messages.ReplaceFilesDialogResult = true;

            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = DataA, ["b.pdf"] = DataB }));
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task KeepsOriginalContentWhenReplacementFails(bool failOnReplace)
        {
            _folder.Files["a.txt"] = OldData;
            _folder.FailingData = failOnReplace ? null : DataA;
            _folder.FailOnReplace = failOnReplace;
            _messages.ReplaceFilesDialogResult = true;

            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = OldData, ["b.pdf"] = DataB }));
            Assert.That(_messages.NotSavedAttachments, Is.EqualTo(new[] { "a.txt" }));
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task ReportsFailedLookupAndSavesTheOthers()
        {
            _folder.FailingLookup = "NUL";

            await SaveAllAsync(_folder, ("good.txt", DataA), ("NUL", OldData), ("other.txt", DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["good.txt"] = DataA, ["other.txt"] = DataB }));
            Assert.That(_messages.NotSavedAttachments, Is.EqualTo(new[] { "NUL" }));
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task ReportsFailedFilesAndSavesTheOthers()
        {
            _folder.FailingFile = "a.txt";

            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.NotSavedAttachments, Is.EqualTo(new[] { "a.txt" }));
            Assert.That(_folder.Files.Keys, Is.EqualTo(new[] { "b.pdf" }));
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task KeepsAttachmentsWithTheSameName()
        {
            await SaveAllAsync(_folder, ("a.txt", DataA), ("A.txt", DataB), ("a.txt", OldData)).ConfigureAwait(false);

            Assert.That(_folder.Files.Keys, Is.EqualTo(new[] { "a.txt", "A (2).txt", "a (3).txt" }));
        }

        [Test]
        public async Task DoesNotSaveOutsideOfTheSelectedFolder()
        {
            await SaveAllAsync(_folder, ("../a.txt", DataA), (null, DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files.Keys, Is.EqualTo(new[] { "a.txt", "attachment" }));
        }
    }
}

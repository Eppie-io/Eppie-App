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

            public Task<bool> ItemExistsAsync(string fileName)
            {
                return fileName == FailingLookup ? throw new ArgumentException(fileName) : Task.FromResult(Files.ContainsKey(fileName));
            }

            public Task WriteNewFileAsync(string fileName, byte[] data)
            {
                if (fileName == FailingFile || Files.ContainsKey(fileName))
                {
                    throw new IOException(fileName);
                }

                Files.Add(fileName, data);
                return Task.CompletedTask;
            }
        }

        private sealed class FakeFileOperationProvider : IFileOperationProvider
        {
            private readonly Queue<IDestinationFolder?> _folders;

            public FakeFileOperationProvider(params IDestinationFolder?[] folders)
            {
                _folders = new Queue<IDestinationFolder?>(folders);
            }

            public Task<IDestinationFolder> SelectDestinationFolderAsync() => Task.FromResult(_folders.Dequeue()!);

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
            _messages.ChooseAnotherFolderDialogResult = false;
            _messages.ConflictingFiles.Clear();
            _messages.NotSavedAttachments.Clear();
            _errors.Errors.Clear();
        }

        private Task SaveAllAsync(IDestinationFolder? folder, params (string? Name, byte[] Data)[] attachments)
        {
            return SaveAllAsync(new FakeFileOperationProvider(folder), attachments);
        }

        private async Task SaveAllAsync(IFileOperationProvider fileOperationProvider, params (string? Name, byte[] Data)[] attachments)
        {
            var viewModel = new MessagePageViewModel();
            viewModel.SetMessageService(_messages);
            viewModel.SetErrorHandler(_errors);

            foreach (var (name, data) in attachments)
            {
                viewModel.Attachments.Add(new Attachment { FileName = name, Data = data });
            }

            var command = (IAsyncRelayCommand)viewModel.SaveAllAttachmentsCommand;
            await command.ExecuteAsync(fileOperationProvider).ConfigureAwait(false);
        }

        [Test]
        public async Task SavesAllAttachmentsWithOriginalNames()
        {
            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = DataA, ["b.pdf"] = DataB }));
            Assert.That(_messages.ConflictingFiles, Is.Empty);
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task DoesNothingWhenFolderSelectionIsCanceled()
        {
            await SaveAllAsync((IDestinationFolder?)null, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task SavesNothingWhenFilesExistAndAnotherFolderIsNotChosen()
        {
            _folder.Files["a.txt"] = OldData;

            await SaveAllAsync(_folder, ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.ConflictingFiles, Is.EqualTo(new[] { "a.txt" }));
            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = OldData }));
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task AsksForAnotherFolderUntilThereAreNoConflicts()
        {
            var secondFolder = new FakeFolder();
            var thirdFolder = new FakeFolder();
            _folder.Files["a.txt"] = OldData;
            secondFolder.Files["b.pdf"] = OldData;
            _messages.ChooseAnotherFolderDialogResult = true;

            await SaveAllAsync(new FakeFileOperationProvider(_folder, secondFolder, thirdFolder), ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(_messages.ConflictingFiles, Is.EqualTo(new[] { "a.txt", "b.pdf" }));
            Assert.That(_folder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = OldData }));
            Assert.That(secondFolder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["b.pdf"] = OldData }));
            Assert.That(thirdFolder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = DataA, ["b.pdf"] = DataB }));
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
            Assert.That(_errors.Errors, Is.Empty);
        }

        [Test]
        public async Task ReportsOnlyFailedLookupsOfTheFinalFolder()
        {
            var secondFolder = new FakeFolder();
            _folder.Files["a.txt"] = OldData;
            _folder.FailingLookup = "b.pdf";
            _messages.ChooseAnotherFolderDialogResult = true;

            await SaveAllAsync(new FakeFileOperationProvider(_folder, secondFolder), ("a.txt", DataA), ("b.pdf", DataB)).ConfigureAwait(false);

            Assert.That(secondFolder.Files, Is.EquivalentTo(new Dictionary<string, byte[]> { ["a.txt"] = DataA, ["b.pdf"] = DataB }));
            Assert.That(_messages.NotSavedAttachments, Is.Empty);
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

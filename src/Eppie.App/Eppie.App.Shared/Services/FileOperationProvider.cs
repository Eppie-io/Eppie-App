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

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Eppie.App.Common;
using Eppie.App.UI.Tools;
using Eppie.App.ViewModels.Services;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;

#if WINDOWS_UWP
using Windows.UI.Xaml;
#else 
using Microsoft.UI.Xaml;
#endif

namespace Eppie.App.Services
{
    public class FileOperationProvider : IFileOperationProvider
    {
        public virtual Task<IEnumerable<AttachedFileInfo>> LoadFilesAsync()
        {
            return SelectAndLoadFilesDataAsync();
        }

        public async Task SaveToFileAsync(byte[] data, string fileName)
        {
            await SaveDataToFileAsync(fileName, data).ConfigureAwait(true);
        }

        public async Task SaveToTempFileAndOpenAsync(byte[] data, string fileName)
        {
            await SaveDataToTempFileAndOpenAsync(fileName, data).ConfigureAwait(true);
        }

        public async Task<IDestinationFolder> SelectDestinationFolderAsync()
        {
            FolderPicker folderPicker = FolderPickerBuilder.CreateBuilder(App.MainWindow)
                                                           .Configure((picker) =>
                                                           {
                                                               picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                                                               picker.FileTypeFilter.Add("*");
                                                           })
                                                           .Build();

            StorageFolder folder = await folderPicker.PickSingleFolderAsync();
            return folder is null ? null : new DestinationFolder(folder);
        }

        private static async Task SaveDataToFileAsync(string fileName, byte[] data)
        {
            var normalizedFileName = AttachmentFileNameNormalizer.Normalize(fileName);

            FileSavePicker fileSavePicker = FileSavePickerBuilder.CreateBuilder(App.MainWindow)
                                                                 .Configure((picker) =>
                                                                 {
                                                                     picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;

                                                                     var extension = Path.GetExtension(normalizedFileName);
                                                                     if (string.IsNullOrEmpty(extension))
                                                                     {
                                                                         picker.FileTypeChoices.Add("", new List<string>() { "." });
                                                                     }
                                                                     else
                                                                     {
                                                                         picker.FileTypeChoices.Add(extension, new List<string>() { extension });
                                                                     }

                                                                     picker.SuggestedFileName = normalizedFileName;
                                                                 })
                                                                 .Build();

            var file = await fileSavePicker.PickSaveFileAsync();
            if (file != null)
            {
                using (var fileStream = await file.OpenAsync(FileAccessMode.ReadWrite))
                {
                    await fileStream.WriteAsync(data.AsBuffer());
                }
            }
        }

        private static async Task SaveDataToTempFileAndOpenAsync(string fileName, byte[] data)
        {
            var tempFolder = ApplicationData.Current.TemporaryFolder;
            var normalizedFileName = AttachmentFileNameNormalizer.Normalize(fileName);
            var file = await tempFolder.CreateFileAsync(normalizedFileName, CreationCollisionOption.GenerateUniqueName);
            if (file != null)
            {
                using (var fileStream = await file.OpenAsync(FileAccessMode.ReadWrite))
                {
                    await fileStream.WriteAsync(data.AsBuffer());
                }

                // UnoBug: (Uno0001) Implement Uno platform-specific file launch logic
                // look at https://github.com/unoplatform/uno/pull/23082/changes#diff-9a822cbcc08341821b59501b53c602d4e1dab140bc68df3d04a8dca9239551c6
                // look at https://github.com/unoplatform/uno/issues/5910
                await Launcher.LaunchFileAsync(file);
            }
        }

        private static async Task<IEnumerable<AttachedFileInfo>> SelectAndLoadFilesDataAsync()
        {
            var files = await SelectFiles().ConfigureAwait(true);

            var attachedFiles = await LoadFilesData(files).ConfigureAwait(true);

            return attachedFiles;
        }

        protected static async Task<IReadOnlyList<AttachedFileInfo>> LoadFilesData(IReadOnlyList<IStorageItem> files)
        {
            var attachedFiles = new List<AttachedFileInfo>();
            if (files.Count > 0)
            {
                foreach (StorageFile file in files)
                {
                    var attachedFile = await ReadFileDataAsync(file).ConfigureAwait(true);
                    if (attachedFile != null)
                    {
                        attachedFiles.Add(attachedFile);
                    }
                }
            }

            return attachedFiles;
        }

        private static async Task<IReadOnlyList<StorageFile>> SelectFiles()
        {
            FileOpenPicker fileOpenPicker = FileOpenPickerBuilder.CreateBuilder(App.MainWindow)
                                             .Configure((picker) =>
                                             {
                                                 picker.ViewMode = PickerViewMode.Thumbnail;
                                                 picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
                                                 picker.FileTypeFilter.Add("*");
                                             })
                                             .Build();

            return await fileOpenPicker.PickMultipleFilesAsync();
        }

        protected static async Task<AttachedFileInfo> ReadFileDataAsync(StorageFile file)
        {
            using (var fileStream = await file.OpenReadAsync())
            {
                if (fileStream != null && fileStream.CanRead)
                {
                    var buffer = new Windows.Storage.Streams.Buffer((uint)fileStream.Size);
                    await fileStream.ReadAsync(buffer, (uint)fileStream.Size, Windows.Storage.Streams.InputStreamOptions.None);
                    return new AttachedFileInfo { Path = file.Path, Name = file.Name, Data = buffer.ToArray() };
                }

                return null;
            }
        }

        private sealed class DestinationFolder : IDestinationFolder
        {
            private readonly StorageFolder _folder;

            public DestinationFolder(StorageFolder folder)
            {
                _folder = folder;
            }

            public async Task<bool> ItemExistsAsync(string fileName)
            {
                return await _folder.TryGetItemAsync(fileName) != null;
            }

            public async Task WriteNewFileAsync(string fileName, byte[] data)
            {
                var file = await _folder.CreateFileAsync(fileName, CreationCollisionOption.FailIfExists);

                try
                {
                    using (var fileStream = await file.OpenAsync(FileAccessMode.ReadWrite))
                    {
                        await fileStream.WriteAsync(data.AsBuffer());

                        // Uno: the browser stream does not wait for the data to be written when it is disposed
                        await fileStream.FlushAsync();
                    }
                }
                catch (Exception)
                {
                    await file.DeleteAsync();
                    throw;
                }
            }

            public async Task ReplaceFileAsync(string sourceFileName, string fileName)
            {
                var source = await _folder.GetFileAsync(sourceFileName);
                bool isTargetChanged = false;

                try
                {
                    var target = await _folder.GetFileAsync(fileName);

#if __ANDROID__ || __IOS__ || __WASM__
                    // Uno: for files from the folder picker MoveAndReplaceAsync opens the target file as read-only and fails,
                    // CopyAndReplaceAsync keeps the end of the target file when it is longer than the source file
                    using (var sourceStream = await source.OpenStreamForReadAsync())
                    using (var targetStream = await target.OpenStreamForWriteAsync())
                    {
                        isTargetChanged = true;
                        targetStream.SetLength(0);
                        await sourceStream.CopyToAsync(targetStream);
                        await targetStream.FlushAsync();
                    }

                    await source.DeleteAsync();
#elif HAS_UNO
                    // Uno: MoveAndReplaceAsync deletes the target file before moving the source file,
                    // so the target file would be lost if the move fails
                    File.Move(source.Path, target.Path, overwrite: true);
#else
                    await source.MoveAndReplaceAsync(target);
#endif
                }
                catch (Exception)
                {
                    if (!isTargetChanged && await ItemExistsAsync(fileName))
                    {
                        await source.DeleteAsync();
                    }

                    throw;
                }
            }
        }
    }
}

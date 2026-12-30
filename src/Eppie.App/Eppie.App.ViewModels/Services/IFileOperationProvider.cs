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
using System.Threading.Tasks;

namespace Eppie.App.ViewModels.Services
{
    public class AttachedFileInfo
    {
        public string Name { get; set; }
        public string Path { get; set; }
        public byte[] Data { get; set; }
    }

    /// <summary>
    /// Folder chosen by the user as a destination for saved files.
    /// </summary>
    public interface IDestinationFolder
    {
        /// <summary>
        /// Check whether the folder already contains an item named <paramref name="fileName"/>.
        /// </summary>
        Task<bool> ItemExistsAsync(string fileName);

        /// <summary>
        /// Store <paramref name="data"/> to a new file. Fails when the item already exists, a partly written file is removed.
        /// </summary>
        Task WriteNewFileAsync(string fileName, byte[] data);

        /// <summary>
        /// Replace the existing file <paramref name="fileName"/> with the file <paramref name="sourceFileName"/> from the same folder.
        /// If it fails, the source file is removed only when the existing file is still intact.
        /// </summary>
        Task ReplaceFileAsync(string sourceFileName, string fileName);
    }

    public static class DestinationFolderExtensions
    {
        /// <summary>
        /// Store <paramref name="data"/> to the file in the folder.
        /// </summary>
        /// <param name="replaceExisting">If false, the operation fails when the file already exists.</param>
        public static async Task SaveFileAsync(this IDestinationFolder folder, string fileName, byte[] data, bool replaceExisting)
        {
            if (folder is null)
            {
                throw new ArgumentNullException(nameof(folder));
            }

            if (!replaceExisting)
            {
                await folder.WriteNewFileAsync(fileName, data).ConfigureAwait(true);
                return;
            }

            // The existing file is not touched until the new content is completely written
            string temporaryFileName = $"{Guid.NewGuid():N}.tmp";
            await folder.WriteNewFileAsync(temporaryFileName, data).ConfigureAwait(true);
            await folder.ReplaceFileAsync(temporaryFileName, fileName).ConfigureAwait(true);
        }
    }

    public interface IFileOperationProvider
    {
        /// <summary>
        /// Get data from files which user choose.
        /// </summary>
        /// <returns>Files content.</returns>
        Task<IEnumerable<AttachedFileInfo>> LoadFilesAsync();

        /// <summary>
        /// Store <paramref name="data"/> to file user choose.
        /// </summary>
        /// <param name="fileName">Name for file. User can change it.</param>
        Task SaveToFileAsync(byte[] data, string fileName);

        /// <summary>
        /// Store <paramref name="data"/> to temporary file and open it.
        /// </summary>
        /// <param name="fileName">Name for temporary file.</param>
        Task SaveToTempFileAndOpenAsync(byte[] data, string fileName);

        /// <summary>
        /// Let the user choose a folder to save files to.
        /// </summary>
        /// <returns>Selected folder or null if the user canceled the selection.</returns>
        Task<IDestinationFolder> SelectDestinationFolderAsync();
    }
}

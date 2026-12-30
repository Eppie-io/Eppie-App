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
        /// Store <paramref name="data"/> to the file in the folder.
        /// </summary>
        /// <param name="replaceExisting">If false, the operation fails when the file already exists.</param>
        Task SaveFileAsync(string fileName, byte[] data, bool replaceExisting);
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

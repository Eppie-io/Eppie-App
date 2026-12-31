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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using Eppie.App.Common;
using Eppie.App.ViewModels.Common;
using Eppie.App.ViewModels.Services;
using Tuvi.Core.Entities;

namespace Eppie.App.ViewModels
{
    public class DownloadableAttachment : Attachment
    {
        public ICommand DownloadCommand { get; set; }
        public ICommand OpenCommand { get; set; }

        public string FileExtension => Path.GetExtension(FileName)?.TrimStart('.').ToUpperInvariant() ?? string.Empty;
        public string FileSize => FormatFileSize(Data.Length);

        // ToDo: this needs to be implemented
        public ImageInfo FileThumbnail { get; set; }

        // ToDo: can be moved to Tools
        private static string FormatFileSize(long bytes)
        {
            const int BaseSize = 1024;
            string[] units = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
            double size = bytes;
            int unitIndex = 0;

            while (size >= BaseSize && unitIndex < units.Length - 1)
            {
                size /= BaseSize;
                unitIndex++;
            }

            return $"{size:0.##} {units[unitIndex]}";
        }
    }

    public static class DownloadableAttachmentConvertor
    {
        public static DownloadableAttachment ToDownloadableAttachment(this Attachment attachment, ICommand downloadCommand, ICommand openCommand)
        {
            if (attachment is null)
            {
                throw new ArgumentNullException(nameof(attachment));
            }

            if (downloadCommand is null)
            {
                throw new ArgumentNullException(nameof(downloadCommand));
            }

            if (openCommand is null)
            {
                throw new ArgumentNullException(nameof(openCommand));
            }

            return new DownloadableAttachment
            {
                FileName = attachment.FileName,
                Data = attachment.Data,
                DownloadCommand = downloadCommand,
                OpenCommand = openCommand
            };
        }
    }

    public class MessagePageViewModel : BaseMessageViewModel
    {
        private bool _loadingContent;
        public bool LoadingContent
        {
            get { return _loadingContent; }
            set { SetProperty(ref _loadingContent, value); }
        }

        public ExternalContentDecider ExternalContentDecider { get; } = new ExternalContentDecider();

        private Task<MessageInfo> _messageLoadTask;

        public ICommand ReplyCommand => new RelayCommand(Reply);
        public ICommand ReplyAllCommand => new RelayCommand(ReplyAll);
        public ICommand ForwardCommand => new RelayCommand(Forward);
        public ICommand MarkMessageAsReadCommand => new AsyncRelayCommand(MarkMessageAsReadAsync);
        public ICommand MarkMessageAsUnreadCommand => new AsyncRelayCommand(MarkMessageAsUnreadAsync);
        public ICommand FlagMessageCommand => new AsyncRelayCommand(FlagMessageAsync);
        public ICommand UnflagMessageCommand => new AsyncRelayCommand(UnflagMessageAsync);
        public ICommand SaveAllAttachmentsCommand => new AsyncRelayCommand<IFileOperationProvider>(SaveAllAttachmentsAsync);

        public bool HasMultipleAttachments => Attachments.Count > 1;

        public override void OnNavigatedTo(object data)
        {
            try
            {
                if (data is MessageInfo messageInfo)
                {
                    MessageInfo = messageInfo;
                    LoadExternalContentPolicy();

                    _messageLoadTask = GetMessageBodyAsync();
                }
            }
            catch (MessageIsNotExistException)
            {
                GoBackCommand.Execute(null);
            }

            base.OnNavigatedTo(data);
        }

        private void LoadExternalContentPolicy()
        {
            ExternalContentDecider.Policy = MessageInfo.Account.ExternalContentPolicy;
            OnPropertyChanged(nameof(ExternalContentDecider));
        }

        private async Task SetupMessageAsync()
        {
            SetAttachments();

            if (!MessageInfo.IsMarkedAsRead)
            {
                await MarkMessageAsReadAsync().ConfigureAwait(true);
            }
        }

        private void Reply()
        {
            if (MessageInfo != null)
            {
                NavigationService?.NavigateToMessageComposer(new ReplyMessageData(MessageInfo, GetLocalizedString("MessageHeadLines"), Core.GetTextUtils(), _messageLoadTask));
            }
        }

        private void ReplyAll()
        {
            if (MessageInfo != null)
            {
                NavigationService?.NavigateToMessageComposer(new ReplyAllMessageData(MessageInfo, GetLocalizedString("MessageHeadLines"), Core.GetTextUtils(), _messageLoadTask));
            }
        }

        private void Forward()
        {
            if (MessageInfo != null)
            {
                NavigationService?.NavigateToMessageComposer(new ForwardMessageData(MessageInfo, GetLocalizedString("MessageHeadLines"), Core.GetTextUtils(), _messageLoadTask));
            }
        }

        private Task MarkMessageAsReadAsync()
        {
            return ApplyMessageCommandAsync(MessageInfo, m => m.MarkAsRead(), Core.MarkMessagesAsReadAsync);
        }

        private Task MarkMessageAsUnreadAsync()
        {
            return ApplyMessageCommandAsync(MessageInfo, m => m.MarkAsUnread(), Core.MarkMessagesAsUnReadAsync);
        }

        private Task FlagMessageAsync()
        {
            return ApplyMessageCommandAsync(MessageInfo, m => m.Flag(), Core.FlagMessagesAsync);
        }

        private Task UnflagMessageAsync()
        {
            return ApplyMessageCommandAsync(MessageInfo, m => m.Unflag(), Core.UnflagMessagesAsync);
        }

        private async Task ApplyMessageCommandAsync(MessageInfo message,
                                                    Action<MessageInfo> quickAction,
                                                    Func<IEnumerable<Message>, CancellationToken, Task> command)
        {
            try
            {
                quickAction(MessageInfo);
                await command(new List<Message>() { MessageInfo.MessageData }, default).ConfigureAwait(true);
            }
            catch (Exception e)
            {
                OnError(e);
            }
        }

        private async Task<MessageInfo> GetMessageBodyAsync()
        {
            LoadingContent = true;

            try
            {
                MessageInfo.MessageData = await Core.GetMessageBodyHighPriorityAsync(MessageInfo.MessageData).ConfigureAwait(true);

                await SetupMessageAsync().ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                OnError(ex);
            }
            finally
            {
                LoadingContent = false;
            }

            return MessageInfo;
        }

        private void SetAttachments()
        {
            Attachments.Clear();

            var attachments = MessageInfo.Attachments
                    .Select(attachment => attachment.ToDownloadableAttachment(SaveAttachmentCommand, OpenAttachmentCommand))
                    .ToList<Attachment>();

            AddAttachments(attachments);
            OnPropertyChanged(nameof(HasMultipleAttachments));
        }

        private async Task SaveAllAttachmentsAsync(IFileOperationProvider fileOperationProvider)
        {
            try
            {
                if (fileOperationProvider is null)
                {
                    throw new ArgumentNullException(nameof(fileOperationProvider));
                }

                var files = GetFilesToSave();
                var failedFiles = new List<string>();

                IDestinationFolder folder = await SelectFolderWithoutConflictsAsync(fileOperationProvider, files.Keys, failedFiles).ConfigureAwait(true);
                if (folder is null)
                {
                    return;
                }

                foreach (var file in files.Where(file => !failedFiles.Contains(file.Key)))
                {
                    try
                    {
                        await folder.WriteNewFileAsync(file.Key, file.Value).ConfigureAwait(true);
                    }
                    catch (Exception)
                    {
                        // One failed file should not prevent the others from being saved
                        failedFiles.Add(file.Key);
                    }
                }

                if (failedFiles.Count > 0)
                {
                    await MessageService.ShowAttachmentsNotSavedMessageAsync(failedFiles).ConfigureAwait(true);
                }
            }
            catch (Exception e)
            {
                OnError(e);
            }
        }

        /// <summary>
        /// Let the user choose a folder until it contains none of the files, so existing files are never overwritten.
        /// </summary>
        /// <param name="failedFiles">Receives the names that could not be checked in the selected folder.</param>
        /// <returns>Selected folder or null if the user canceled the selection.</returns>
        private async Task<IDestinationFolder> SelectFolderWithoutConflictsAsync(IFileOperationProvider fileOperationProvider, IEnumerable<string> fileNames, List<string> failedFiles)
        {
            while (true)
            {
                IDestinationFolder folder = await fileOperationProvider.SelectDestinationFolderAsync().ConfigureAwait(true);
                if (folder is null)
                {
                    return null;
                }

                var existingFiles = new List<string>();
                failedFiles.Clear();

                foreach (var fileName in fileNames)
                {
                    try
                    {
                        if (await folder.ItemExistsAsync(fileName).ConfigureAwait(true))
                        {
                            existingFiles.Add(fileName);
                        }
                    }
                    catch (Exception)
                    {
                        // The name may be not allowed by the file system, the other files can still be saved
                        failedFiles.Add(fileName);
                    }
                }

                if (existingFiles.Count == 0)
                {
                    return folder;
                }

                if (!await MessageService.ShowChooseAnotherFolderDialogAsync(existingFiles).ConfigureAwait(true))
                {
                    return null;
                }
            }
        }

        /// <summary>
        /// Attachments can have the same name, so a number is added to keep all of them: "file.txt", "file (2).txt".
        /// </summary>
        private Dictionary<string, byte[]> GetFilesToSave()
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);

            foreach (var attachment in Attachments)
            {
                string originalName = AttachmentFileNameNormalizer.Normalize(attachment.FileName);
                string fileName = originalName;

                for (int number = 2; files.ContainsKey(fileName); number++)
                {
                    fileName = $"{Path.GetFileNameWithoutExtension(originalName)} ({number}){Path.GetExtension(originalName)}";
                }

                files.Add(fileName, attachment.Data);
            }

            return files;
        }
    }
}

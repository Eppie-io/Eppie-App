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

using NUnit.Framework;
using Tuvi.Core.Entities;

namespace Eppie.App.ViewModels.Tests
{
    [TestFixture]
    public sealed class MessagesViewModelLoadingTests
    {
        internal sealed class ControlledMessagesViewModel : MessagesViewModel
        {
            public List<Message?> RequestedCursors { get; } = new();
            public List<TaskCompletionSource<IReadOnlyList<Message>>> PendingLoads { get; } = new();

            protected override Task<IReadOnlyList<Message>> LoadMoreMessagesAsync(int count, Message lastMessage, CancellationToken cancellationToken)
            {
                RequestedCursors.Add(lastMessage);
                var completion = new TaskCompletionSource<IReadOnlyList<Message>>(TaskCreationOptions.RunContinuationsAsynchronously);
                PendingLoads.Add(completion);
                return completion.Task;
            }
        }

        [Test]
        public void CanceledLoadDoesNotAccessInactiveMessageList()
        {
            using var model = new ControlledMessagesViewModel();
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(async () =>
                await model.LoadMoreItemsAsync(1, cancellation.Token).ConfigureAwait(false));
            Assert.That(model.PendingLoads, Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task CanceledResultDoesNotChangeCurrentListCursor(bool finishCurrentLoadFirst)
        {
            using var model = new ControlledMessagesViewModel
            {
                MessageList = new ManagedCollection<MessageInfo>()
            };
            using var cancellation = new CancellationTokenSource();
            var oldLoad = model.LoadMoreItemsAsync(1, cancellation.Token);

            cancellation.Cancel();
            model.MessageList = null;
            model.Reset();

            if (!finishCurrentLoadFirst)
            {
                model.PendingLoads[0].SetResult(new[] { CreateMessage(2) });
                Assert.ThrowsAsync<OperationCanceledException>(async () => await oldLoad.ConfigureAwait(false));
            }

            model.MessageList = new ManagedCollection<MessageInfo>();
            var currentMessage = CreateMessage(1);
            var currentLoad = model.LoadMoreItemsAsync(1, CancellationToken.None);
            Assert.That(model.RequestedCursors[1], Is.Null);
            model.PendingLoads[1].SetResult(new[] { currentMessage });
            var currentItems = await currentLoad.ConfigureAwait(false);
            Assert.That(currentItems.Single().MessageData, Is.SameAs(currentMessage));

            if (finishCurrentLoadFirst)
            {
                model.PendingLoads[0].SetResult(new[] { CreateMessage(2) });
                Assert.ThrowsAsync<OperationCanceledException>(async () => await oldLoad.ConfigureAwait(false));
            }

            var nextLoad = model.LoadMoreItemsAsync(1, CancellationToken.None);
            Assert.That(model.RequestedCursors[2], Is.SameAs(currentMessage));
            model.PendingLoads[2].SetResult(Array.Empty<Message>());
            await nextLoad.ConfigureAwait(false);
        }

        private static Message CreateMessage(uint id)
        {
            return new Message
            {
                Id = id,
                Date = DateTimeOffset.UtcNow.AddMinutes(-id),
                Folder = new Folder
                {
                    Id = 1,
                    FullName = "Inbox",
                    Account = new Account { Email = new EmailAddress("account@example.test") },
                    Attributes = FolderAttributes.Inbox
                }
            };
        }
    }
}

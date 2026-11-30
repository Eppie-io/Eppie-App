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
using System.Diagnostics.CodeAnalysis;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml.Controls;
using Eppie.App.UI.Extensions;
using Eppie.App.ViewModels;
using Eppie.App.ViewModels.Messages;
using Eppie.App.ViewModels.Services;
using Eppie.App.UI.Common;

#if WINDOWS_UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Navigation;
using Frame = Windows.UI.Xaml.Controls.Frame;
#else
using Microsoft.UI.Xaml.Navigation;
#endif

namespace Eppie.App.Views
{
    internal partial class MainPageBase : BasePage<MainPageViewModel>
    {
    }

    internal sealed partial class MainPage : MainPageBase, IErrorHandler
    {
        private Frame ActiveContentFrame => messageFrame.Content != null ? messageFrame : contentFrame;
        internal bool CanGoBackInContent(Frame frame = null)
        {
            frame = frame ?? ActiveContentFrame;
            return ReferenceEquals(frame, messageFrame) ? messageFrame.Content != null : frame.CanGoBack;
        }
        private static double MessageSplitViewMinWidth => Math.Max(
            (double)App.Current.Resources["MessageContentMaxWidth"] * 1.5,
            (double)App.Current.Resources["MessageContentMaxWidth"] + ((GridLength)App.Current.Resources["MessageListMinWidth"]).Value);
        private static double MessageProportionalViewMinWidth => Math.Max(
            MessageSplitViewMinWidth, ((GridLength)App.Current.Resources["MessageListMinWidth"]).Value * 3);

        public ICommand OpenComposeMessageCommand => new RelayCommand(OpenComposeMessage);

        public ICommand ShowAllMessagesCommand => new RelayCommand(ShowAllMessages);

        public ICommand MailBoxItemClickCommand => new RelayCommand<MailBoxItem>(MailBoxItemClick);

        public ICommand MailBoxItemDropCommand => new RelayCommand<MailBoxItem>(MailBoxItemDropMessages, IsDropMessagesAllowed);

        public ICommand NewFolderCommand => new RelayCommand<MailBoxItem>(NewFolder);

        public ICommand MailboxSettingsCommand => new RelayCommand<MailBoxItem>(OpenMailboxSettings);

        public ICommand RemoveMailboxCommand => new RelayCommand<MailBoxItem>(RemoveMailbox);

        public ICommand RenameFolderCommand => new RelayCommand<MailBoxItem>(RenameFolder);

        public ICommand DeleteFolderCommand => new RelayCommand<MailBoxItem>(DeleteFolder);

        public ICommand ShowAboutPageCommand => new RelayCommand(ShowAboutPage);

        public ICommand ShowAddressManagerCommand => new RelayCommand(ShowAddressManager);

        public ICommand OpenContactsPanelCommand => new RelayCommand(ToggleContactsPanelPane);

        public ICommand OpenMailboxesPanelCommand => new RelayCommand(ToggleMailboxesPanelPane);

        public ICommand OpenAIAgentsPanelCommand => new RelayCommand(ToggleAIAgentsPane);

        public ICommand ShowPreviewCommand => new RelayCommand(ShowPreview);

        public ICommand ClosePaneCommand => new RelayCommand(ClosePane);

        public MainPage()
        {
            this.InitializeComponent();

            ViewModel.InitializeMailboxModel(MailBoxItemClickCommand, MailBoxItemDropCommand);
            ViewModel.MailBoxesModel.NewFolderCommand = NewFolderCommand;
            ViewModel.MailBoxesModel.MailboxSettingsCommand = MailboxSettingsCommand;
            ViewModel.MailBoxesModel.RemoveMailboxCommand = RemoveMailboxCommand;
            ViewModel.MailBoxesModel.RenameFolderCommand = RenameFolderCommand;
            ViewModel.MailBoxesModel.DeleteFolderCommand = DeleteFolderCommand;

            NavigationMenu.PaneOpened += OnNavigationPaneToggled;
            NavigationMenu.PaneClosed += OnNavigationPaneToggled;

            WeakReferenceMessenger.Default.Register<ContactSelectedMessage>(this, OnContactSelected);
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            var app = App.Current as App;

            if (e.NavigationMode != NavigationMode.Back)
            {
                ShowAllMessagesCommand.Execute(this);

                var settings = app?.LocalSettingsService;

                if (settings != null)
                {
                    NavigationMenu.IsPaneOpen = settings.IsNavigationPaneOpen;
                }

                if (settings != null && settings.LastSidePane != SidePaneKind.None)
                {
                    OpenPane(settings.LastSidePane);
                }

                OpenAddressManagerPaneIfNeeded();
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            CloseMessage();
            base.OnNavigatedFrom(e);
        }

        internal async void NavigateContent(Type pageType, object parameter)
        {
            try
            {
                if (messageFrame.Content is ComposeMessagePage composer)
                {
                    var goBack = composer.ViewModel.GoBackCommand;
                    if (!goBack.CanExecute(null))
                    {
                        return;
                    }

                    await ((IAsyncRelayCommand)goBack).ExecuteAsync(null).ConfigureAwait(true);
                    if (ReferenceEquals(messageFrame.Content, composer) || !ReferenceEquals(Frame?.Content, this))
                    {
                        return;
                    }
                }

                var frame = pageType == typeof(MessagePage) || pageType == typeof(ComposeMessagePage)
                    ? messageFrame : contentFrame;
                var resetMessageHistory = ReferenceEquals(frame, messageFrame) &&
                    (pageType == typeof(MessagePage) || messageFrame.Content == null);
                frame.Navigate(pageType, parameter);
                if (resetMessageHistory)
                {
                    messageFrame.BackStack.Clear();
                }
            }
            catch (Exception ex)
            {
                OnError(ex);
            }
        }

        internal bool TryGoBackInContent(Frame frame = null)
        {
            frame = frame ?? ActiveContentFrame;
            if (!CanGoBackInContent(frame))
            {
                return false;
            }

            if (frame.CanGoBack)
            {
                frame.GoBack();
            }
            else
            {
                CloseMessage();
            }

            return true;
        }

        private void ContentFrame_Navigated(object sender, NavigationEventArgs e)
        {
            if (e.NavigationMode == NavigationMode.New)
            {
                CloseMessage();
            }
        }

        private void CloseMessage()
        {
            messageFrame.Content = null;
            messageFrame.BackStack.Clear();
            messageFrame.ForwardStack.Clear();
        }

        private void OnNavigationViewItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
        {
            if (args.IsSettingsInvoked)
            {
                ShowAppSettings();
            }
            else if (args.InvokedItemContainer is DependencyObject dependencyObject)
            {
                AttachedCommands.GetClickCommand(dependencyObject)?.Execute(null);
            }
        }

        private void OnNavigationPaneToggled(NavigationView sender, object args)
        {
            var app = Eppie.App.App.Current as Eppie.App.App;
            var settings = app?.LocalSettingsService;
            if (settings != null)
            {
                settings.IsNavigationPaneOpen = sender.IsPaneOpen;
            }
        }

        private void ShowAboutPage()
        {
            ViewModel.ShowAbout();
        }

        private void ShowPreview()
        {
            ViewModel.ShowPreview();
        }

        private SidePaneKind _openedPane = SidePaneKind.None;

        private void ToggleAIAgentsPane()
        {
            if (splitView.IsPaneOpen && _openedPane == SidePaneKind.AIAgentsPanel)
            {
                ClosePane();
            }
            else
            {
                OpenPane(SidePaneKind.AIAgentsPanel);
            }
        }

        private void ShowAddressManager()
        {
            ViewModel.ShowAddressManager();
        }

        private void ToggleContactsPanelPane()
        {
            if (splitView.IsPaneOpen && _openedPane == SidePaneKind.ContactsPanel)
            {
                ClosePane();
            }
            else
            {
                OpenPane(SidePaneKind.ContactsPanel);
            }
        }

        private void ToggleMailboxesPanelPane()
        {
            if (splitView.IsPaneOpen && _openedPane == SidePaneKind.MailboxesPanel)
            {
                ClosePane();
            }
            else
            {
                OpenPane(SidePaneKind.MailboxesPanel);
            }
        }

        private void OpenPane(SidePaneKind kind)
        {
            splitView.IsPaneOpen = true;
            _openedPane = kind;

            // Todo: Move paneFrame to UI Component.

            switch (kind)
            {
                case SidePaneKind.AIAgentsPanel:
                    paneFrame.Navigate(typeof(AIAgentsManagerPage));
                    break;
                case SidePaneKind.ContactsPanel:
                    paneFrame.Navigate(typeof(ContactsPanelPage));
                    break;
                case SidePaneKind.MailboxesPanel:
                    paneFrame.Navigate(typeof(MailboxesPanelPage), ViewModel.MailBoxesModel);
                    ViewModel.UpdateAccountsList();
                    break;
                default:
                    break;
            }

            SavePaneState();
        }

        private async void OpenAddressManagerPaneIfNeeded()
        {
            try
            {
                if (await ViewModel.IsAccountListEmptyAsync())
                {
                    ShowAddressManager();
                }
            }
            catch (Exception ex)
            {
                ViewModel.OnError(ex);
            }
        }

        private void ClosePane()
        {
            splitView.IsPaneOpen = false;
            _openedPane = SidePaneKind.None;
            SavePaneState();
        }

        private void SavePaneState()
        {
            var app = App.Current as App;
            var settings = app?.LocalSettingsService;
            if (settings != null)
            {
                settings.LastSidePane = _openedPane;
            }
        }


        private void OpenComposeMessage()
        {
            _ = ViewModel.WriteNewMessageAsync();
        }

        private void ShowAllMessages()
        {
            ViewModel.ShowAllMessages(this);
        }

        private void ShowAppSettings()
        {
            ViewModel.ShowAppSettings();
        }

        [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Event handler is referenced from XAML and must be an instance method.")]
        private void OnElementClearing(ItemsRepeater sender, ItemsRepeaterElementClearingEventArgs args)
        {
            var infoBar = args.Element as InfoBar;
            if (infoBar != null)
            {
                infoBar.IsOpen = true;
            }
        }

        private void MailBoxItemDropMessages(MailBoxItem item)
        {
            ViewModel.MailBoxItemDropMessages(item);
        }

        private bool IsDropMessagesAllowed(MailBoxItem item)
        {
            return ViewModel.MailBoxItemIsDropMessagesAllowed(item);
        }

        public void SetMessageService(IMessageService messageService)
        {
            throw new NotImplementedException();
        }

        public void OnError(Exception ex, bool silent = false)
        {
            if (!silent)
            {
                ViewModel.OnError(ex);
            }
        }

        private void MailBoxItemClick(MailBoxItem mailBoxItem)
        {
            ViewModel.ShowMailBoxMessages(mailBoxItem, this);
        }

        private void OnContactSelected(object recipient, ContactSelectedMessage message)
        {
            ViewModel.ShowContactMessages(message.Value, this);
        }

        private void NewFolder(MailBoxItem mailBoxItem)
        {
            if (mailBoxItem is null || !mailBoxItem.IsRootItem)
            {
                return;
            }

            var stringProvider = UI.Resources.StringProvider.GetInstance();
            _ = UITools.ShowTextInputDialogAsync(
                stringProvider.GetString("NewFolderDialogTitle"),
                stringProvider.GetString("NewFolderDialogPrimaryButtonText"),
                stringProvider.GetString("NewFolderDialogCloseButtonText"),
                stringProvider.GetString("NewFolderDialogTextBoxHeader"),
                string.Empty,
                this.XamlRoot,
                async (folderName) =>
                {
                    if (!string.IsNullOrWhiteSpace(folderName))
                    {
                        try
                        {
                            await ViewModel.CreateFolderAsync(mailBoxItem.Account.Email, folderName).ConfigureAwait(true);
                        }
                        catch (Exception ex)
                        {
                            OnError(ex);
                        }
                    }
                });
        }

        private async void OpenMailboxSettings(MailBoxItem mailBoxItem)
        {
            if (mailBoxItem is null || !mailBoxItem.IsRootItem)
            {
                return;
            }

            try
            {
                var account = await ViewModel.GetAccountAsync(mailBoxItem.Account.Email).ConfigureAwait(true);
                if (account != null)
                {
                    ViewModel.OpenMailboxSettings(account);
                }
            }
            catch (Exception ex)
            {
                OnError(ex);
            }
        }

        private async void RemoveMailbox(MailBoxItem mailBoxItem)
        {
            if (mailBoxItem is null || !mailBoxItem.IsRootItem)
            {
                return;
            }

            try
            {
                var account = await ViewModel.GetAccountAsync(mailBoxItem.Account.Email).ConfigureAwait(true);
                if (account != null)
                {
                    await ViewModel.RemoveAccountAsync(account).ConfigureAwait(true);
                }
            }
            catch (Exception ex)
            {
                OnError(ex);
            }
        }

        private void RenameFolder(MailBoxItem mailBoxItem)
        {
            if (mailBoxItem is null || mailBoxItem.IsRootItem || mailBoxItem.Folder is null)
            {
                return;
            }

            var stringProvider = UI.Resources.StringProvider.GetInstance();
            _ = UITools.ShowTextInputDialogAsync(
                stringProvider.GetString("RenameFolderDialogTitle"),
                stringProvider.GetString("RenameFolderDialogPrimaryButtonText"),
                stringProvider.GetString("RenameFolderDialogCloseButtonText"),
                stringProvider.GetString("RenameFolderDialogTextBoxHeader"),
                mailBoxItem.Text,
                this.XamlRoot,
                async (newFolderName) =>
                {
                    if (!string.IsNullOrWhiteSpace(newFolderName) && newFolderName != mailBoxItem.Text)
                    {
                        try
                        {
                            // For now, only support simple folders renaming
                            if (mailBoxItem.Folder.Folders.Count == 1)
                            {
                                await ViewModel.RenameFolderAsync(mailBoxItem.Account.Email, mailBoxItem.Folder.Folders[0], newFolderName).ConfigureAwait(true);

                                ShowAllMessages();
                            }
                            else
                            {
                                throw new NotImplementedException("Only simple folders renaming is supported.");
                            }
                        }
                        catch (Exception ex)
                        {
                            OnError(ex);
                        }
                    }
                });
        }

        private async void DeleteFolder(MailBoxItem mailBoxItem)
        {
            if (mailBoxItem is null || mailBoxItem.IsRootItem || mailBoxItem.Folder is null)
            {
                return;
            }

            try
            {
                // For now, only support simple folders deletion.
                if (mailBoxItem.Folder.Folders.Count == 1)
                {
                    await ViewModel.DeleteFolderAsync(mailBoxItem.Account.Email, mailBoxItem.Folder.Folders[0]).ConfigureAwait(true);

                    ShowAllMessages();
                }
                else
                {
                    throw new NotImplementedException("Only simple folders deletion is supported.");
                }
            }
            catch (Exception ex)
            {
                OnError(ex);
            }
        }

        public override void HandleBack()
        {
            if (ActiveContentFrame.Content is FrameworkElement page &&
                page.DataContext is BaseMessageViewModel viewModel &&
                viewModel.GoBackCommand.CanExecute(null))
            {
                viewModel.GoBackCommand.Execute(null);
            }
        }
    }
}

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
using Eppie.App.Views;
using Eppie.App.ViewModels;
using Eppie.App.ViewModels.Common;
using Eppie.App.ViewModels.Services;
using Tuvi.Core.Entities;
using Tuvi.OAuth2;
using TuviPgpLib.Entities;

#if WINDOWS_UWP
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
#else
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
#endif

namespace Eppie.App.Services
{
    public class NavigationService : INavigationService
    {
        protected Frame MainFrame { get; }
        private MainPage CurrentMainPage => MainFrame?.Content as MainPage;
        private readonly Page _sourcePage;
        private Frame BackFrame => _sourcePage == null ? MainFrame : _sourcePage.Frame;

        public NavigationService(Frame mainFrame)
        {
            MainFrame = mainFrame;
        }

        private NavigationService(Frame mainFrame, Page sourcePage) : this(mainFrame)
        {
            _sourcePage = sourcePage;
        }

        internal NavigationService ForPage(Page page) => new NavigationService(MainFrame, page);

        public void NavigateToMainPage()
        {
            Navigate(typeof(MainPage));
        }

        public void NavigateToWelcomePage()
        {
            Navigate(typeof(WelcomePage));
        }

        public void NavigateToSeedGenerator()
        {
            Navigate(typeof(SeedGeneratePage));
        }

        public void NavigateToSeedRestorer()
        {
            Navigate(typeof(SeedRestorePage));
        }

        public void NavigateToSeedRestorer(SeedRestoreActions action)
        {
            Navigate(typeof(SeedRestorePage), action);
        }

        public void NavigateToPasswordManager(PasswordActions action)
        {
            Navigate(typeof(PasswordPage), action);
        }

        public void NavigateToPasswordManager(PasswordStartContext context)
        {
            Navigate(typeof(PasswordPage), context);
        }


        public void NavigateToMessageComposer(NewMessageData messageData)
        {
            NavigateContent(typeof(ComposeMessagePage), messageData);
        }

        public void NavigateToMessageViewer(MessageInfo messageInfo)
        {
            NavigateContent(typeof(MessagePage), messageInfo);
        }

        public void NavigateToAllMessages(IErrorHandler errorHandler)
        {
            NavigateContent(typeof(AllMessagesPage),
                            new AllMessagesPageViewModel.NavigationData() { ErrorHandler = errorHandler });
        }

        public void NavigateToFolderMessages(MailBoxItem mailBoxItem, IErrorHandler errorHandler)
        {
            NavigateContent(typeof(FolderMessagesPage),
                            new FolderMessagesPageViewModel.NavigationData()
                            {
                                MailBoxItem = mailBoxItem,
                                ErrorHandler = errorHandler
                            });
        }

        public void NavigateToContactMessages(ContactItem contactItem, IErrorHandler errorHandler)
        {
            NavigateContent(typeof(ContactMessagesPage),
                            new ContactMessagesPageViewModel.NavigationData()
                            {
                                ContactItem = contactItem,
                                ErrorHandler = errorHandler
                            });
        }

        public void NavigateToAbout()
        {
            NavigateContent(typeof(AboutPage));
        }

        public void NavigateToAddressManager()
        {
            NavigateContent(typeof(AddressManagerPage));
        }

        public void NavigateToAppSettings()
        {
            NavigateContent(typeof(AppSettingsPage));
        }

        public void NavigateToEppieAddressSettings(Account account = null)
        {
            NavigateContent(typeof(EppieAddressSettingsPage), account);
        }

        public void NavigateToBitcoinAddressSettings(Account account = null)
        {
            NavigateContent(typeof(BitcoinAddressSettingsPage), account);
        }

        public void NavigateToEthereumAddressSettings(Account account = null)
        {
            NavigateContent(typeof(EthereumAddressSettingsPage), account);
        }

        public void NavigateToProtonAddressSettings(Account account = null)
        {
            NavigateContent(typeof(ProtonAddressSettingsPage), account);
        }

        public void NavigateToEmailAddressSettings(Account account = null, bool isReloginNeeded = false)
        {
            if (isReloginNeeded)
            {
                NavigateContent(typeof(EmailAddressSettingsPage), new EmailAddressSettingsPageViewModel.NeedReloginData { Account = account });
            }
            else
            {
                NavigateContent(typeof(EmailAddressSettingsPage), account);
            }
        }

        public void NavigateToEmailAddressSettings(MailService mailService)
        {
            NavigateContent(typeof(EmailAddressSettingsPage), mailService);
        }

        public void NavigateToLocalAIAgentSettings(LocalAIAgent agent = null)
        {
            NavigateContent(typeof(LocalAIAgentSettingsPage), agent);
        }

        public void NavigateToListPgpKeys()
        {
            NavigateContent(typeof(PgpKeysPage));
        }

        public void NavigateToPgpKeyInformation(PgpKeyInfo info)
        {
            NavigateContent(typeof(PgpKeyPage), info);
        }

        public bool CanGoBack()
        {
            var frame = BackFrame;
            return frame != null && (CurrentMainPage?.CanGoBackInContent(_sourcePage?.Frame) == true || frame.CanGoBack);
        }

        public void GoBack()
        {
            var frame = BackFrame;
            if (frame != null && CurrentMainPage?.TryGoBackInContent(_sourcePage?.Frame) != true && frame.CanGoBack)
            {
                frame.GoBack();
            }
        }

        public void ExitApplication()
        {
            Application.Current.Exit(); // ToDo: Uno0001
        }

        private void Navigate(Type pageType, object parameter = null)
        {
            MainFrame?.Navigate(pageType, parameter);
        }

        private void NavigateContent(Type pageType, object parameter = null)
        {
            if (CurrentMainPage is MainPage page)
            {
                page.NavigateContent(pageType, parameter);
            }
            else
            {
                Navigate(pageType, parameter);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using PCServicesSystem.Models;
using PCServicesSystem.Views.Components;

namespace PCServicesSystem.Controllers
{
    /// <summary>
    /// Enforces role-based screen access in the loader (not only via hidden menu items)
    /// and manages the lifecycle of the active UserControl screen inside MainShell.
    /// </summary>
    public sealed class NavigationController
    {
        private readonly UserRole _role;
        private readonly Func<ScreenKey, UserRole, ScreenBase> _screenFactory;
        private readonly Panel _contentHost;
        private readonly Action<ScreenKey> _onNavigated;
        private ScreenBase _activeScreen;

        public ScreenBase ActiveScreen { get { return _activeScreen; } }

        public NavigationController(
            UserRole role,
            Panel contentHost,
            Func<ScreenKey, UserRole, ScreenBase> screenFactory,
            Action<ScreenKey> onNavigated)
        {
            _role = role;
            _contentHost = contentHost;
            _screenFactory = screenFactory;
            _onNavigated = onNavigated;
        }

        public async Task<bool> NavigateAsync(ScreenKey screen)
        {
            // Enforce authorization directly in the screen loader.
            if (!RoleMenuConfig.IsAllowed(_role, screen))
            {
                MessageBox.Show(
                    "Your role (" + RoleMenuConfig.GetRoleSubtitle(_role) + ") does not have access to this screen.",
                    "Access denied",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            if (_activeScreen != null)
            {
                _contentHost.Controls.Remove(_activeScreen);
                _activeScreen.Dispose();
                _activeScreen = null;
            }

            _activeScreen = _screenFactory(screen, _role);
            _activeScreen.Dock = DockStyle.Fill;
            _contentHost.Controls.Add(_activeScreen);
            if (_onNavigated != null) _onNavigated(screen);
            await _activeScreen.LoadScreenAsync();
            return true;
        }

        public async Task NavigateDefaultAsync()
        {
            IReadOnlyList<RoleMenuItem> menu = RoleMenuConfig.GetMenuForRole(_role);
            if (menu.Count > 0)
                await NavigateAsync(menu[0].Screen);
        }
    }
}

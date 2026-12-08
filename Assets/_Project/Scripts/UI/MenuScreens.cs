using System;

namespace PowerCutCrew.UI
{
    /// <summary>The screens of the main menu; the live street behind it (MenuBackdrop) moves its camera to match.</summary>
    public enum MenuScreen { Title = 0, Play = 1, Settings = 2, Credits = 3, HowToPlay = 4 }

    /// <summary>Which menu screen is showing. The main menu sets it, the backdrop's camera director listens (UI does not know the backdrop).</summary>
    public static class MenuScreens
    {
        public static MenuScreen Current { get; private set; }

        public static event Action<MenuScreen> Changed;

        public static void Show(MenuScreen screen)
        {
            Current = screen;
            Changed?.Invoke(screen);
        }
    }
}

# MouseDoze

Keep your screens dark while your Windows PC keeps running. MouseDoze pauses one mouse when Windows turns off the displays and restores it when they come back on. Press a key on your keyboard to wake the screens.

**[Download MouseDoze for Windows x64](https://github.com/kolefield/MouseDoze/releases/latest/download/MouseDoze-x64.msi)** · [Release notes](https://github.com/kolefield/MouseDoze/releases/latest)

## Get started

You’ll need 64-bit Windows 10 or 11, administrator access, a supported HID mouse and a separate physical HID keyboard. Use a keyboard with its own connection. A mouse and keyboard on one shared receiver may fail the safety check.

1. Run **MouseDoze-x64.msi** and choose **Install**. Windows may show an unknown publisher warning because the installer is unsigned.
2. Open **MouseDoze** from Start. Choose the mouse you want to pause. If two entries have similar names, compare their VID and PID with **Device Manager → Properties → Details → Hardware Ids**.
3. If your wireless mouse wakes the screens when it goes idle, check **Include this mouse’s media buttons**. Some gaming mice send a media event when they disconnect. This also pauses media buttons on the same receiver.
4. Leave **Retry once if Windows blocks a pause** checked if your mouse software prevents MouseDoze from controlling the entire mouse. This can cause a brief flash before the screens go dark again.
5. Press **Shift** on your separate keyboard and choose **Enable**. Close the window. MouseDoze starts with Windows and applies to everyone on this PC.

Keep your usual display shortcut, idle timer or case button. If you use the case button, its Windows power action should already be **Turn off the display**. MouseDoze leaves that setting alone.

## Find MouseDoze in the system tray

Look for the teal mouse and crescent moon near the clock. If Windows hides it, open the **^** menu and drag the icon beside the clock. Click the icon to open settings. Right-click to see the status, pause protection or resume with your saved devices. Windows may ask for administrator approval when you use these controls.

**Last pause was partial** means a driver blocked at least one mouse interface during the previous cycle. Open settings for the counts.

## Try it once while you’re at the desk

Turn the displays off. Wait a few seconds and move the mouse. The screens should stay dark. Press **Shift** and check that the screens come back on and the pointer moves. For an unexpected wireless wake, repeat the test without touching anything for longer than the mouse’s idle timer.

MouseDoze responds to Windows turning off the displays together. Turning off a single monitor with its own switch may leave Windows reporting the displays as on. PC sleep and hibernation have separate wake settings. Other input devices, apps and mouse buttons that act as keyboard keys can still wake the screens.

If the displays come back on, reopen **MouseDoze**. The last cycle shows how many mouse and media interfaces Windows allowed it to pause. **Blocked** means Windows refused at least one request. For example, Razer Synapse can keep a mouse interface open. Other selected interfaces stay protected when possible. You can try exiting your mouse software for one cycle to compare the result.

When a pause is blocked, the optional retry helper turns the screens back off once if they wake without input from your verified keyboard. It also covers wakes from other sources, such as an app or another mouse. It lets the next wake through to avoid a loop. If Windows misses your first keypress, press **Shift** again. The helper starts when you finish interactive setup and at sign-in. After a silent installation, sign out and back in to start it.

## If you need your mouse back

- Press a key on your verified keyboard. If you disconnect that keyboard, MouseDoze checks for its absence every few seconds while the mouse is paused and tries to release the mouse. A wireless receiver may stay connected even when its keyboard loses power.
- To stop protection, open **MouseDoze** from Start and choose **Pause & restore**. You can use Tab and Enter. To remove the app, use **Settings → Apps → Installed apps → MouseDoze → Uninstall**.
- If something goes wrong, connect another USB keyboard or mouse. A full Windows **Restart** clears temporary device disables. If you change USB ports or replace a device, open MouseDoze and set it up again.

## What stays active

MouseDoze never disables keyboards, USB receivers or hubs. It works only on the chosen mouse interfaces and, if selected, their media controls. It skips a cycle if the verified keyboard is missing, and leaves devices active if the service starts while the screens are already off.

Setup checks your keyboard’s device identity. With retry enabled, MouseDoze.Wake also checks the input source while the displays are off and for a short time as they wake. It reads only the device header, never which key you pressed. Device selections and recovery information stay on the PC. There is no account or network connection required.

[Report a problem](https://github.com/kolefield/MouseDoze/issues) with your Windows version, mouse model, connection type and what happened. Please omit device serial numbers.

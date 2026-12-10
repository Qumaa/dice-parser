import { dotnet } from './_framework/dotnet.js';

// keys the interactive mode handles besides the ones that type a character (codes as in .NET's ConsoleKey)
const Keys = {
    Backspace: 8, Tab: 9, Enter: 13, Escape: 27, PageUp: 33, PageDown: 34,
    End: 35, Home: 36, LeftArrow: 37, UpArrow: 38, RightArrow: 39, DownArrow: 40, Delete: 46, C: 67
};
const commandKeys = new Set(Object.values(Keys).filter(key => key !== Keys.C));

const terminal = new Terminal({
    fontFamily: '"Cascadia Mono", Consolas, "DejaVu Sans Mono", monospace',
    fontSize: 15,
    cursorBlink: true,
    scrollback: 0,
    theme: { background: '#0c0c0c' }
});
const fit = new FitAddon.FitAddon();
terminal.loadAddon(fit);
terminal.open(document.getElementById('terminal'));
fit.fit();
terminal.write('Loading...');

const { getAssemblyExports, getConfig } = await dotnet.create();
const app = (await getAssemblyExports(getConfig().mainAssemblyName)).DiceRoll.Web.WebTerminal;

const draw = frame => terminal.write(frame);

terminal.reset();
draw(app.Start(terminal.cols, terminal.rows));

// Keys go to .NET as they are, not as the characters xterm.js would make of them. Whatever the app doesn't take
// (F5, Ctrl+V and other browser shortcuts) is left to the browser; a paste then arrives through onData.
terminal.attachCustomKeyEventHandler(event => {
    if (event.type !== 'keydown')
        return false;

    // AltGr is Ctrl+Alt on Windows, and it types characters
    const altGraph = event.getModifierState('AltGraph');
    const control = event.ctrlKey && !altGraph;
    const alt = event.altKey && !altGraph;

    if (control && event.keyCode === Keys.C && terminal.hasSelection()) {
        navigator.clipboard.writeText(terminal.getSelection());
        terminal.clearSelection();
        event.preventDefault();
        return false;
    }

    const typed = event.key.length === 1 && !control && !alt && !event.metaKey;
    const command = commandKeys.has(event.keyCode) || (control && event.keyCode === Keys.C);

    if (!typed && !command)
        return false;

    // a char crosses into .NET as its code, and 0 is '\0': the key types nothing
    const character = typed ? event.key.charCodeAt(0) : 0;

    event.preventDefault();
    draw(app.Press(event.keyCode, character, event.shiftKey, alt, control, terminal.cols, terminal.rows));
    return false;
});

// The wheel scrolls the history. Left to xterm.js, it would send arrow sequences that arrive as typed text.
// A touchpad reports small steps in pixels: they add up until they make whole rows.
let wheelRows = 0;

terminal.attachCustomWheelEventHandler(event => {
    event.preventDefault();

    const rowHeight = terminal.element.clientHeight / terminal.rows;
    wheelRows += event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY
        : event.deltaMode === WheelEvent.DOM_DELTA_PAGE ? event.deltaY * terminal.rows
        : event.deltaY / rowHeight;

    const rows = Math.trunc(wheelRows);
    wheelRows -= rows;

    if (rows > 0)
        draw(app.ScrollDown(rows, terminal.cols, terminal.rows));
    else if (rows < 0)
        draw(app.ScrollUp(-rows, terminal.cols, terminal.rows));

    return false;
});

terminal.onData(text => draw(app.Type(text, terminal.cols, terminal.rows)));
terminal.onResize(({ cols, rows }) => draw(app.Resize(cols, rows)));
window.addEventListener('resize', () => fit.fit());

terminal.focus();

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

// The wheel and swipes scroll the history. Left to xterm.js, they would send arrow sequences, which are history
// navigation. A touchpad or a finger moves a few pixels at a time: they add up until they make whole rows.
// Positive is the way of the wheel turned down: to the older output.
let scrolledRows = 0;

const rowHeight = () => terminal.element.clientHeight / terminal.rows;

function scroll(rows) {
    scrolledRows += rows;

    const whole = Math.trunc(scrolledRows);
    scrolledRows -= whole;

    if (whole > 0)
        draw(app.ScrollDown(whole, terminal.cols, terminal.rows));
    else if (whole < 0)
        draw(app.ScrollUp(-whole, terminal.cols, terminal.rows));
}

terminal.attachCustomWheelEventHandler(event => {
    event.preventDefault();

    scroll(event.deltaMode === WheelEvent.DOM_DELTA_LINE ? event.deltaY
        : event.deltaMode === WheelEvent.DOM_DELTA_PAGE ? event.deltaY * terminal.rows
        : event.deltaY / rowHeight());

    return false;
});

// A finger going up pulls the text up, as a wheel turned down does. Captured before xterm.js sees the move.
// The page keeps every swipe (touch-action: none): a browser that may take one over cancels it midway.
let touchY = 0;

terminal.element.addEventListener('touchstart', event => {
    touchY = event.touches[0].clientY;
}, { capture: true, passive: true });

terminal.element.addEventListener('touchmove', event => {
    event.stopPropagation();
    event.preventDefault();

    const y = event.touches[0].clientY;
    scroll((touchY - y) / rowHeight());
    touchY = y;
}, { capture: true, passive: false });

terminal.onData(text => draw(app.Type(text, terminal.cols, terminal.rows)));
terminal.onResize(({ cols, rows }) => draw(app.Resize(cols, rows)));

// the terminal's box changes with the window and, on a phone, with the on-screen keyboard
new ResizeObserver(() => fit.fit()).observe(document.getElementById('terminal'));

// On touch devices the line is typed in a plain one-line field rather than in xterm.js: a phone keyboard composes
// whole words (suggestions, autocorrect) that xterm.js would only show once finished, and gives a multi-line field
// a line break key instead of Send. The field is invisible: every change of its text or cursor goes to the app,
// which draws the line. Keys that change the line by themselves (Enter, Tab, ↑, ↓, Esc) copy it back.
const line = document.getElementById('line');

const edit = () =>
    draw(app.Edit(line.value, line.selectionStart ?? line.value.length, terminal.cols, terminal.rows));

// the field takes the line and its cursor from the app, after the app changed them by itself
function syncLine() {
    line.value = app.Input();
    const cursor = app.InputCursor();
    line.setSelectionRange(cursor, cursor);
}

function press(key) {
    draw(app.Press(key, 0, false, false, false, terminal.cols, terminal.rows));
    syncLine();
}

// the terminal's cell under a point of the page
function cellAt(x, y) {
    const screen = terminal.element.querySelector('.xterm-screen').getBoundingClientRect();
    const clamp = (value, count) => Math.min(Math.max(value, 0), count - 1);

    return {
        row: clamp(Math.floor((y - screen.top) / (screen.height / terminal.rows)), terminal.rows),
        column: clamp(Math.floor((x - screen.left) / (screen.width / terminal.cols)), terminal.cols)
    };
}

if (matchMedia('(pointer: coarse)').matches) {
    // A tap on the terminal types into the field and must not move the focus into xterm.js. A tap in the line
    // puts its cursor there, as a tap in a text does on a phone.
    terminal.textarea.setAttribute('inputmode', 'none');
    terminal.textarea.addEventListener('focus', () => line.focus());
    terminal.element.addEventListener('mousedown', event => {
        event.preventDefault();
        event.stopPropagation();
        line.focus();

        const cell = cellAt(event.clientX, event.clientY);
        draw(app.Tap(cell.row, cell.column, terminal.cols, terminal.rows));
        syncLine();
    }, { capture: true });

    // xterm.js draws the cursor of a terminal without focus as a hollow box, and the focus is the field's: while
    // the field has it, the cursor looks as active as it does on a computer
    line.addEventListener('focus', () => terminal.options.cursorInactiveStyle = 'block');
    line.addEventListener('blur', () => terminal.options.cursorInactiveStyle = 'outline');

    line.addEventListener('input', edit);
    document.addEventListener('selectionchange', () => {
        if (document.activeElement === line)
            edit();
    });

    line.addEventListener('keydown', event => {
        if (event.key !== 'Enter' && event.keyCode !== Keys.Enter)
            return;

        event.preventDefault();
        edit();
        press(Keys.Enter);
    });

    line.focus();
} else {
    terminal.focus();
}

// Buttons for the keys a phone keyboard lacks. Pressed without taking the focus, so the keyboard stays open.
for (const button of document.querySelectorAll('#keys button')) {
    button.addEventListener('pointerdown', event => {
        event.preventDefault();
        press(Number(button.dataset.key));
    });
}

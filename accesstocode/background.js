let windowId = null;

async function abrirOuFocarJanela() {
  if (windowId !== null) {
    try {
      await chrome.windows.update(windowId, { focused: true });
      return;
    } catch {
      windowId = null;
    }
  }

  const win = await chrome.windows.create({
    url: chrome.runtime.getURL("janela.html"),
    type: "popup",
    width: 480,
    height: 640,
    focused: true
  });

  windowId = win.id ?? null;
}

chrome.action.onClicked.addListener(() => {
  abrirOuFocarJanela();
});

chrome.commands.onCommand.addListener((command) => {
  if (command === "abrir-super-janela") {
    abrirOuFocarJanela();
  }
});

chrome.windows.onRemoved.addListener((closedId) => {
  if (closedId === windowId) {
    windowId = null;
  }
});
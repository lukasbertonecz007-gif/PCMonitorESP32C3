const host = window.chrome?.webview;

const $ = (id) => document.getElementById(id);
const clamp = (value, min = 0, max = 100) => Math.max(min, Math.min(max, Number(value) || 0));
const pct = (value) => `${clamp(value).toFixed(0)}%`;

const state = {
  connected: false,
  logs: [],
  telemetry: null,
  options: {
    ports: ["COM6"],
    defaultPorts: ["COM6"],
    languages: [{ value: "Czech", label: "Čeština" }, { value: "English", label: "Angličtina" }],
    cpuTempPreferences: [{ value: "Auto", label: "Auto" }],
    gpuTempPreferences: [{ value: "Auto", label: "Auto" }]
  },
  settings: {
    language: "Czech",
    defaultComPort: "COM6",
    startWithWindows: false,
    sleepWhenMonitorsOff: true,
    autoReconnect: true,
    lowPowerWhenIdle: false,
    tempAlertsEnabled: true,
    idleSeconds: 60,
    lowPowerIntervalMs: 1000,
    cpuTempAlertC: 90,
    gpuTempAlertC: 90,
    cpuTempPreference: "Auto",
    gpuTempPreference: "Auto"
  }
};

function send(type, data = {}) {
  if (host) {
    host.postMessage({ type, data });
  }
}

function fillSelect(select, items, selectedValue) {
  const values = (items || []).map((item) => typeof item === "string" ? { value: item, label: item } : item);
  select.innerHTML = "";
  for (const item of values) {
    const option = document.createElement("option");
    option.value = item.value;
    option.textContent = item.label || item.value;
    select.append(option);
  }
  if (selectedValue && values.some((item) => item.value === selectedValue)) {
    select.value = selectedValue;
  }
}

function renderState(payload = {}) {
  Object.assign(state, payload);
  if (payload.options) state.options = { ...state.options, ...payload.options };
  if (payload.settings) state.settings = { ...state.settings, ...payload.settings };

  const status = payload.status || {};
  state.connected = Boolean(status.connected ?? state.connected);

  fillSelect($("portSelect"), state.options.ports, status.selectedPort || state.settings.defaultComPort);
  fillSelect($("defaultPortSelect"), state.options.defaultPorts, state.settings.defaultComPort);
  fillSelect($("languageSelect"), state.options.languages, state.settings.language);
  fillSelect($("cpuTempSelect"), state.options.cpuTempPreferences, state.settings.cpuTempPreference);
  fillSelect($("gpuTempSelect"), state.options.gpuTempPreferences, state.settings.gpuTempPreference);

  $("baudInput").value = status.baudRate ?? 115200;
  $("intervalInput").value = status.intervalMs ?? 250;
  $("startupCheck").checked = Boolean(state.settings.startWithWindows);
  $("sleepCheck").checked = Boolean(state.settings.sleepWhenMonitorsOff);
  $("autoReconnectCheck").checked = Boolean(state.settings.autoReconnect);
  $("lowPowerCheck").checked = Boolean(state.settings.lowPowerWhenIdle);
  $("tempAlertsCheck").checked = Boolean(state.settings.tempAlertsEnabled);
  $("idleInput").value = state.settings.idleSeconds;
  $("lowPowerInput").value = state.settings.lowPowerIntervalMs;
  $("cpuAlertInput").value = state.settings.cpuTempAlertC;
  $("gpuAlertInput").value = state.settings.gpuTempAlertC;

  renderStatus(status);
  if (payload.logs) renderLogs(payload.logs);
}

function renderStatus(status = {}) {
  const pill = $("connectionPill");
  pill.classList.toggle("ok", Boolean(status.connected));
  pill.classList.toggle("danger", !status.connected);
  pill.querySelector("strong").textContent = status.connected ? (status.shortText || "Připojeno") : "Odpojeno";
  $("connectBtn").textContent = status.connected ? "Odpojit" : "Připojit";
  $("lastSend").textContent = status.lastSend || "Nikdy";
  $("lastAck").textContent = status.lastAck || "Nikdy";
  $("sampleMs").textContent = status.sampleMs && status.sampleMs !== "N/A" ? status.sampleMs : "—";
}

function renderTelemetry(data) {
  state.telemetry = data;
  document.body.classList.toggle("is-empty", false);
  renderStatus(data.status || {});

  setText("cpuUsage", data.cpu?.usageText);
  setText("cpuTemp", data.cpu?.tempText);
  setText("cpuCores", data.cpu?.coreText);
  setBar("cpuBar", data.cpu?.usage);

  setText("gpuUsage", data.gpu?.usageText);
  setText("gpuTemp", data.gpu?.tempText);
  setText("vramText", data.gpu?.vramText);
  setBar("gpuBar", data.gpu?.usage);

  setText("ramUsage", data.memory?.ramUsageText);
  setText("ramText", data.memory?.ramText);
  setText("virtualText", data.memory?.virtualText);
  setBar("ramBar", data.memory?.ramUsage);

  setText("powerText", data.power?.text);
  setText("netDown", data.network?.downText);
  setText("netUp", data.network?.upText);
  setText("appRam", data.app?.workingSetText);
  setText("appPrivate", data.app?.privateText);
  setText("appSample", data.app?.sampleText);

  renderDisks(data.disks || []);
}

function renderDebug(data = {}) {
  $("debugPane").textContent = data.debugText || "-- waiting for data --";
  $("packetPane").textContent = data.packetText || "-- no packet sent yet --";
}

function renderDisks(disks) {
  $("diskCount").textContent = String(disks.length);
  const list = $("diskList");
  list.innerHTML = "";
  list.classList.toggle("empty", disks.length === 0);
  if (disks.length === 0) {
    list.textContent = "Žádná data";
    return;
  }

  const visible = disks.slice(0, 5);
  for (const disk of visible) {
    const row = document.createElement("div");
    row.className = "disk-row";
    row.innerHTML = `
      <em title="${escapeHtml(disk.label)}">${escapeHtml(disk.label)}</em>
      <div class="meter"><i style="width:${pct(disk.usage)}"></i></div>
      <strong>${Math.round(clamp(disk.usage))}%</strong>
    `;
    list.append(row);
  }
}

function renderLogs(lines) {
  state.logs = lines || [];
  $("logPane").textContent = state.logs.length ? state.logs.join("\n") : "-- log --";
}

function pushLog(line) {
  state.logs.push(line);
  if (state.logs.length > 220) state.logs = state.logs.slice(-220);
  renderLogs(state.logs);
}

function setText(id, value) {
  $(id).textContent = value && value !== "N/A" ? value : "—";
}

function setBar(id, value) {
  $(id).style.width = pct(value);
}

function escapeHtml(value = "") {
  return String(value).replace(/[&<>"']/g, (ch) => ({
    "&": "&amp;",
    "<": "&lt;",
    ">": "&gt;",
    '"': "&quot;",
    "'": "&#039;"
  }[ch]));
}

function readConnectionPayload() {
  return {
    port: $("portSelect").value,
    baudRate: Number($("baudInput").value),
    intervalMs: Number($("intervalInput").value)
  };
}

function readSettingsPayload() {
  return {
    language: $("languageSelect").value,
    defaultComPort: $("defaultPortSelect").value,
    startWithWindows: $("startupCheck").checked,
    sleepWhenMonitorsOff: $("sleepCheck").checked,
    autoReconnect: $("autoReconnectCheck").checked,
    lowPowerWhenIdle: $("lowPowerCheck").checked,
    tempAlertsEnabled: $("tempAlertsCheck").checked,
    idleSeconds: Number($("idleInput").value),
    lowPowerIntervalMs: Number($("lowPowerInput").value),
    cpuTempAlertC: Number($("cpuAlertInput").value),
    gpuTempAlertC: Number($("gpuAlertInput").value),
    cpuTempPreference: $("cpuTempSelect").value,
    gpuTempPreference: $("gpuTempSelect").value
  };
}

function bindUi() {
  $("refreshPortsBtn").addEventListener("click", () => send("refreshPorts"));
  $("connectBtn").addEventListener("click", () => {
    send(state.connected ? "disconnect" : "connect", readConnectionPayload());
  });
  $("saveSettingsBtn").addEventListener("click", () => send("saveSettings", readSettingsPayload()));
  $("testWakeBtn").addEventListener("click", () => send("testWake"));
  $("testOverloadBtn").addEventListener("click", () => send("testOverload"));
  $("testTempBtn").addEventListener("click", () => send("testTempAlert"));
  $("clearLogBtn").addEventListener("click", () => {
    state.logs = [];
    renderLogs([]);
    send("clearLog");
  });

  for (const tab of document.querySelectorAll(".tab")) {
    tab.addEventListener("click", () => {
      document.querySelectorAll(".tab").forEach((node) => node.classList.remove("active"));
      document.querySelectorAll(".pane").forEach((node) => node.classList.remove("active"));
      tab.classList.add("active");
      $(`${tab.dataset.tab}Pane`).classList.add("active");
    });
  }
}

function useMockData() {
  const emptyPreview = new URLSearchParams(location.search).has("empty");
  renderState({
    status: {
      connected: !emptyPreview,
      shortText: "Připojeno",
      selectedPort: "COM6",
      baudRate: 115200,
      intervalMs: 250,
      lastSend: emptyPreview ? "Nikdy" : "16:42:11",
      lastAck: emptyPreview ? "Nikdy" : "16:42:11.084",
      sampleMs: emptyPreview ? "N/A" : "38 ms"
    },
    logs: ["[16:41:55] Porty obnoveny: COM6", "[16:42:02] Připojeno: COM6 @ 115200"],
    options: {
      ports: ["COM6", "COM8"],
      defaultPorts: ["COM6", "COM8"],
      languages: state.options.languages,
      cpuTempPreferences: [{ value: "Auto", label: "Auto" }, { value: "Package", label: "Package" }, { value: "CoreMax", label: "Jádro max" }],
      gpuTempPreferences: [{ value: "Auto", label: "Auto" }, { value: "Gpu", label: "GPU" }, { value: "HotSpot", label: "Hot Spot" }]
    }
  });

  if (emptyPreview) {
    return;
  }

  renderTelemetry({
    status: {
      connected: true,
      shortText: "Připojeno",
      lastSend: "16:42:11",
      lastAck: "16:42:11.084",
      sampleMs: "38 ms"
    },
    cpu: { usage: 13.2, usageText: "13.2%", tempText: "51.2 °C", coreText: "8 / 16" },
    gpu: { usage: 3.3, usageText: "3.3%", tempText: "51.0 °C", vramText: "1.3 / 11.0 GB" },
    memory: { ramUsage: 47.1, ramUsageText: "47.1%", ramText: "15.0 / 31.9 GB", virtualText: "0.4 / 10.0 GB" },
    power: { text: "27.4 W" },
    network: { downText: "0.05 MB/s", upText: "0.01 MB/s" },
    app: { workingSetText: "154 MB", privateText: "137 MB", sampleText: "38 ms" },
    disks: [{ label: "C:", usage: 61 }, { label: "D:", usage: 24 }, { label: "NVME", usage: 72 }]
  });
  renderDebug({
    debugText: "CPU  13.2%  51.2 °C\nGPU   3.3%  51.0 °C\nRAM  15.0 / 31.9 GB\nPagefile 0.4 / 10.0 GB\nPower 27.4 W",
    packetText: "DATA;\n  cpu=13.2;\n  ct=51.2;\n  gu=3.3;\n  pw=27.4;"
  });
}

host?.addEventListener("message", (event) => {
  const message = event.data || {};
  switch (message.type) {
    case "state":
      renderState(message.data);
      break;
    case "status":
      renderStatus(message.data);
      break;
    case "telemetry":
      renderTelemetry(message.data);
      break;
    case "debug":
      renderDebug(message.data);
      break;
    case "log":
      pushLog(message.data?.line || "");
      break;
    case "logs":
      renderLogs(message.data?.lines || []);
      break;
  }
});

bindUi();

if (host) {
  send("ready");
} else {
  useMockData();
}

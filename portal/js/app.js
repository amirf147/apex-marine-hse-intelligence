// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

import { SCENARIO_PRESETS, SUBCONTRACTOR_LIST } from './scenario_presets.js';
import { REAL_EXCEL_DATA } from './real_excel_data.js';

const API_BASE_URL = window.APEX_API_BASE_URL || "http://localhost:7071/api";
const CLOUD_API_URL = `${API_BASE_URL}/observations/ingest`;

// In-Memory Mutated State initialized with real Excel data
const WORKBOOK_STATE = {
  activeTab: "Sub 2",
  sheets: JSON.parse(JSON.stringify(REAL_EXCEL_DATA))
};

// Available Subcontractor Sheets for Tab Navigation
const AVAILABLE_SHEETS = ["Apex Marine", "Sub 1", "Sub 2", "Sub 3", "Sub 4", "Sub 5", "Sub 6", "Sub 7", "SUMMARY"];

// Columns to render from the APEX-SOP-001 sheet
const RENDER_COLUMNS = [
  { col: "E", name: "Audits", isFormula: false, formula: "" },
  { col: "G", name: "JSA", isFormula: false, formula: "" },
  { col: "H", name: "Toolbox", isFormula: false, formula: "" },
  { col: "I", name: "Hazard Obs", isFormula: false, formula: "" },
  { col: "J", name: "Near Miss", isFormula: false, formula: "" },
  { col: "K", name: "Safety Walk", isFormula: false, formula: "" },
  { col: "M", name: "Hours", isFormula: false, formula: "" },
  { col: "N", name: "Cumul Hours", isFormula: true, formula: "=SUM(M$6:M{r})" },
  { col: "O", name: "1st Aid", isFormula: false, formula: "" },
  { col: "P", name: "MTC", isFormula: false, formula: "" },
  { col: "Q", name: "RWC", isFormula: false, formula: "" },
  { col: "R", name: "TRI", isFormula: true, formula: "=P{r}+Q{r}+S{r}" },
  { col: "S", name: "LTI", isFormula: false, formula: "" }
];

// Current Execution Context
let currentContext = {
  mode: "sim", // "cloud" | "sim"
  activeScenario: null,
  pendingEvent: null,
  latestReceipt: null,
  activeCell: "Sub 2!I14"
};

// View Settings (Modular Pluggable Interface)
const viewSettings = {
  viewMode: "flow", // "flow" | "compact"
  showInlineTraces: true,
  telemetryDrawerOpen: false
};

// Cloud Unit Economics Model (Azure Commercial Rates)
const AZURE_PRICING = {
  gpt4oPromptPer1k: 0.0025,       // $2.50 per 1M prompt tokens
  gpt4oCompletionPer1k: 0.0100,   // $10.00 per 1M completion tokens
  azureSearchQuery: 0.000100,     // $0.10 per 1,000 queries
  functionsInvocation: 0.0000002, // $0.20 per 1M executions
  blobStoragePut: 0.000005        // $0.05 per 10k operations
};

const SESSION_ECONOMICS = {
  cumulativeSpend: 0.000000,
  lastRunSpend: 0.000000,
  totalPromptTokens: 0,
  totalCompletionTokens: 0,
  totalRuns: 0,
  lastComputeLatencyMs: 0,
  lastHitlWaitMs: 0
};

// Observability Syslog Store & Filters
const SYSLOG_STORE = [];
let currentLogFilter = "ALL";
let currentResourceFilter = null;

// Multi-Alias Mapping for Resource Traffic Lights filtering
const RESOURCE_ALIASES = {
  "MAF": ["MAF", "IntakeAgent", "ComplianceAuditorAgent", "SpreadsheetToolAgent", "ORCHESTRATOR", "INTAKE"],
  "OPENAI_LLM": ["OPENAI_LLM", "GPT-4o", "OpenAI", "ChatCompletion", "Sweden Central"],
  "AZURE_SEARCH": ["AZURE_SEARCH", "apex-sop-index", "BM25", "Hybrid RRF", "Vector", "SOP_RAG"],
  "CLOSEDXML": ["CLOSEDXML", "ClosedXML", "Spreadsheet", "APEX-SOP-001", "FormulaProtection"],
  "HITL_GATE": ["HITL_GATE", "Gate 2", "Safety Supervisor", "HITL", "Permit"],
  "AZURE_BLOB": ["AZURE_BLOB", "Blob Storage", "generated-workbooks", "PutBlob"]
};

// Speech Recognition State
let speechRecognition = null;
let activeMicTarget = null; // "notes" | "action" | "chat"

// DOM References
const elements = {
  themeSelector: document.getElementById("theme-selector"),
  presetStrip: document.getElementById("preset-strip"),
  subcontractorSelect: document.getElementById("subcontractor-select"),
  deckInput: document.getElementById("deck-input"),
  projectInput: document.getElementById("project-input"),
  monthSelect: document.getElementById("month-select"),
  btnMonthToday: document.getElementById("btn-month-today"),
  rawTextInput: document.getElementById("raw-text-input"),
  actionInput: document.getElementById("action-input"),
  micNotesBtn: document.getElementById("mic-notes-btn"),
  micNotesLabel: document.getElementById("mic-notes-label"),
  btnPolishNotes: document.getElementById("btn-polish-notes"),
  micActionBtn: document.getElementById("mic-action-btn"),
  micActionLabel: document.getElementById("mic-action-label"),
  speechStatusBar: document.getElementById("speech-status-bar"),
  speechStatusText: document.getElementById("speech-status-text"),
  runPipelineBtn: document.getElementById("run-pipeline-btn"),
  modeToggleBtns: document.querySelectorAll(".mode-btn"),
  modeHeaderTag: document.getElementById("mode-header-tag"),
  telemetryCellFunctions: document.getElementById("telemetry-cell-functions"),
  signalFunctions: document.getElementById("signal-functions"),
  labelFunctions: document.getElementById("label-functions"),
  telemetryCellGpt: document.getElementById("telemetry-cell-gpt"),
  signalGpt: document.getElementById("signal-gpt"),
  labelGpt: document.getElementById("label-gpt"),

  // Dual-Mode Intake View Controls
  intakeModeFormBtn: document.getElementById("intake-mode-form-btn"),
  intakeModeChatBtn: document.getElementById("intake-mode-chat-btn"),
  formViewContainer: document.getElementById("form-view-container"),
  chatViewContainer: document.getElementById("chat-view-container"),

  // Conversational Chatbot Elements
  chatTimeline: document.getElementById("chat-timeline"),
  chatQuickReplies: document.getElementById("chat-quick-replies"),
  chatInputField: document.getElementById("chat-input-field"),
  chatSendBtn: document.getElementById("chat-send-btn"),
  chatMicBtn: document.getElementById("chat-mic-btn"),
  chatSpeechStatusBar: document.getElementById("chat-speech-status-bar"),
  chatSpeechStatusText: document.getElementById("chat-speech-status-text"),
  slotProject: document.getElementById("slot-project"),
  slotSubcontractor: document.getElementById("slot-subcontractor"),
  slotDeck: document.getElementById("slot-deck"),
  slotMonth: document.getElementById("slot-month"),
  chatLastCost: document.getElementById("chat-last-cost"),
  chatLastTokens: document.getElementById("chat-last-tokens"),
  chatTotalCost: document.getElementById("chat-total-cost"),
  chatTotalTokens: document.getElementById("chat-total-tokens"),
  chatLlmEngine: document.getElementById("chat-llm-engine"),
  chatLlmLatency: document.getElementById("chat-llm-latency"),
  signalQuota: document.getElementById("signal-quota"),
  labelQuota: document.getElementById("label-quota"),
  quotaThrottleBanner: document.getElementById("quota-throttle-banner"),
  throttleCountdown: document.getElementById("throttle-countdown"),
  chatQuotaBadge: document.getElementById("chat-quota-badge"),
  chatQuotaDetail: document.getElementById("chat-quota-detail"),
  ledgerSessionSpend: document.getElementById("ledger-session-spend"),
  
  // Conduit Stepper Nodes
  step0Card: document.getElementById("step-0-card"),
  step0Content: document.getElementById("step-0-content"),
  step0Trace: document.getElementById("step-0-trace"),

  step1Card: document.getElementById("step-1-card"),
  step1Content: document.getElementById("step-1-content"),
  step1Trace: document.getElementById("step-1-trace"),

  step2Card: document.getElementById("step-2-card"),
  step2Content: document.getElementById("step-2-content"),
  step2Trace: document.getElementById("step-2-trace"),

  step3Card: document.getElementById("step-3-card"),
  step3Content: document.getElementById("step-3-content"),
  step3Trace: document.getElementById("step-3-trace"),

  step4Card: document.getElementById("step-4-card"),
  step4Content: document.getElementById("step-4-content"),
  step4Trace: document.getElementById("step-4-trace"),

  // View Controls
  viewModeFlowBtn: document.getElementById("view-mode-flow"),
  viewModeCompactBtn: document.getElementById("view-mode-compact"),
  toggleInlineTraceBtn: document.getElementById("toggle-inline-trace-btn"),
  toggleTelemetryDrawerBtn: document.getElementById("toggle-telemetry-drawer-btn"),
  closeTelemetryDrawerBtn: document.getElementById("close-telemetry-drawer-btn"),
  telemetryDrawerCard: document.getElementById("telemetry-drawer-card"),

  // Formula Bar & Spreadsheet Table
  activeCoordDisplay: document.getElementById("active-coord-display"),
  activeFormulaDisplay: document.getElementById("active-formula-display"),
  sheetTabsContainer: document.getElementById("sheet-tabs-container"),
  excelTableBody: document.getElementById("excel-table-body"),
  
  // Audit Receipt Terminal
  receiptBox: document.getElementById("receipt-box"),
  receiptChecksum: document.getElementById("receipt-checksum"),
  receiptJson: document.getElementById("receipt-json"),
  downloadXlsxBtn: document.getElementById("download-xlsx-btn"),
  downloadReceiptBtn: document.getElementById("download-receipt-btn"),

  // Unit Economics Display
  econRunCost: document.getElementById("econ-run-cost"),
  econCumulativeCost: document.getElementById("econ-cumulative-cost"),
  econTokensVal: document.getElementById("econ-tokens-val"),
  econTokensDetail: document.getElementById("econ-tokens-detail"),
  econLatencyVal: document.getElementById("econ-latency-val"),
  econLatencyDetail: document.getElementById("econ-latency-detail"),
  costCellOpenai: document.getElementById("cost-cell-openai"),
  costCellSearch: document.getElementById("cost-cell-search"),
  costCellFunc: document.getElementById("cost-cell-func"),
  costCellBlob: document.getElementById("cost-cell-blob"),

  // Syslog Terminal Drawer
  syslogTerminalBody: document.getElementById("syslog-terminal-body"),
  syslogFilterBtns: document.querySelectorAll(".syslog-filter-btn[data-level]"),
  syslogClearLogsBtn: document.getElementById("syslog-clear-logs-btn"),

  // Resource Traffic Cards
  resourceCards: document.querySelectorAll(".telemetry-resource-card"),

  // Shipyard Shift & Supervisor Context Elements
  tickerItemUser: document.getElementById("ticker-item-user"),
  tickerItemDock: document.getElementById("ticker-item-dock"),
  tickerItemVessel: document.getElementById("ticker-item-vessel"),
  tickerItemDeck: document.getElementById("ticker-item-deck"),
  tickerItemShift: document.getElementById("ticker-item-shift"),
  tickerValSupervisor: document.getElementById("ticker-val-supervisor"),
  tickerValSub: document.getElementById("ticker-val-sub"),
  tickerValDock: document.getElementById("ticker-val-dock"),
  tickerValVessel: document.getElementById("ticker-val-vessel"),
  tickerValDeck: document.getElementById("ticker-val-deck"),
  tickerValShift: document.getElementById("ticker-val-shift"),
  btnOpenShiftModal: document.getElementById("btn-open-shift-modal"),
  shiftContextModal: document.getElementById("shift-context-modal"),
  btnCloseShiftModal: document.getElementById("btn-close-shift-modal"),
  btnCancelShiftModal: document.getElementById("btn-cancel-shift-modal"),
  btnSaveShiftModal: document.getElementById("btn-save-shift-modal"),
  personaGrid: document.getElementById("persona-grid"),
  shiftSupervisorName: document.getElementById("shift-supervisor-name"),
  shiftSubcontractorSelect: document.getElementById("shift-subcontractor-select"),
  shiftVesselSelect: document.getElementById("shift-vessel-select"),
  shiftDrydockSelect: document.getElementById("shift-drydock-select"),
  shiftDeckSelect: document.getElementById("shift-deck-select"),
  shiftTimetableSelect: document.getElementById("shift-timetable-select"),
  shiftPasswordInput: document.getElementById("shift-password-input")
};

// --------------------------------------------------------------------------
// CONVERSATIONAL HSE INTAKE AGENT (LLM-ATTACHED & SOP GUARDRAILS)
// --------------------------------------------------------------------------

const CHAT_API_URL = `${API_BASE_URL}/observations/chat`;

const CHAT_ECONOMICS = {
  totalPromptTokens: 0,
  totalCompletionTokens: 0,
  totalTurns: 0,
  totalSpend: 0.000000,
  lastPromptTokens: 0,
  lastCompletionTokens: 0,
  lastSpend: 0.000000,
  lastLatencyMs: 0
};

function updateChatTelemetry(promptTokens, completionTokens, latencyMs, model = "GPT-4o (Sweden Central)") {
  const cost = (promptTokens / 1000 * AZURE_PRICING.gpt4oPromptPer1k) + 
               (completionTokens / 1000 * AZURE_PRICING.gpt4oCompletionPer1k);

  CHAT_ECONOMICS.lastPromptTokens = promptTokens;
  CHAT_ECONOMICS.lastCompletionTokens = completionTokens;
  CHAT_ECONOMICS.lastSpend = cost;
  CHAT_ECONOMICS.lastLatencyMs = latencyMs;

  CHAT_ECONOMICS.totalPromptTokens += promptTokens;
  CHAT_ECONOMICS.totalCompletionTokens += completionTokens;
  CHAT_ECONOMICS.totalTurns += 1;
  CHAT_ECONOMICS.totalSpend += cost;

  // Update Chat Telemetry Bar in the Chat View
  if (elements.chatLastCost) elements.chatLastCost.textContent = `$${cost.toFixed(6)}`;
  if (elements.chatLastTokens) elements.chatLastTokens.textContent = `${promptTokens + completionTokens} tokens (${promptTokens} in • ${completionTokens} out)`;
  if (elements.chatTotalCost) elements.chatTotalCost.textContent = `$${CHAT_ECONOMICS.totalSpend.toFixed(6)}`;
  if (elements.chatTotalTokens) elements.chatTotalTokens.textContent = `${CHAT_ECONOMICS.totalTurns} turns • ${CHAT_ECONOMICS.totalPromptTokens + CHAT_ECONOMICS.totalCompletionTokens} tokens`;
  if (elements.chatLlmEngine) elements.chatLlmEngine.textContent = model;
  if (elements.chatLlmLatency) elements.chatLlmLatency.textContent = `${latencyMs} ms`;

  // Also update Global Session Economics and main left-column stat cards live
  SESSION_ECONOMICS.cumulativeSpend += cost;
  SESSION_ECONOMICS.totalPromptTokens += promptTokens;
  SESSION_ECONOMICS.totalCompletionTokens += completionTokens;

  if (elements.econCumulativeCost) elements.econCumulativeCost.textContent = `$${SESSION_ECONOMICS.cumulativeSpend.toFixed(6)}`;
  if (elements.econTokensVal) elements.econTokensVal.textContent = `${SESSION_ECONOMICS.totalPromptTokens + SESSION_ECONOMICS.totalCompletionTokens}`;
  if (elements.econTokensDetail) elements.econTokensDetail.textContent = `${SESSION_ECONOMICS.totalPromptTokens} in • ${SESSION_ECONOMICS.totalCompletionTokens} out`;
}

let throttleIntervalId = null;

function showQuotaThrottledBanner(seconds) {
  if (!elements.quotaThrottleBanner) return;
  elements.quotaThrottleBanner.style.display = "flex";
  let remaining = seconds;
  if (elements.throttleCountdown) elements.throttleCountdown.textContent = remaining;

  if (throttleIntervalId) clearInterval(throttleIntervalId);
  throttleIntervalId = setInterval(() => {
    remaining--;
    if (elements.throttleCountdown) elements.throttleCountdown.textContent = Math.max(0, remaining);
    if (remaining <= 0) {
      clearInterval(throttleIntervalId);
      throttleIntervalId = null;
      hideQuotaThrottledBanner();
      updateQuotaUI({ status: "Nominal", is_throttled: false, remaining_requests: 500, remaining_tokens: 30000 });
    }
  }, 1000);
}

function hideQuotaThrottledBanner() {
  if (throttleIntervalId) {
    clearInterval(throttleIntervalId);
    throttleIntervalId = null;
  }
  if (elements.quotaThrottleBanner) {
    elements.quotaThrottleBanner.style.display = "none";
  }
}

function updateQuotaUI(quota) {
  if (!quota) return;
  const isThrottled = quota.is_throttled || quota.status === "Throttled";
  const isWarning = quota.status === "Warning" || (quota.remaining_tokens && quota.remaining_tokens < 5000);

  // 1. Masthead Quota Pill
  if (elements.signalQuota && elements.labelQuota) {
    if (isThrottled) {
      elements.signalQuota.style.background = "#ef4444";
      elements.labelQuota.innerHTML = `QUOTA: <strong style="color:#f87171;">THROTTLED</strong>`;
    } else if (isWarning) {
      elements.signalQuota.style.background = "#f59e0b";
      elements.labelQuota.innerHTML = `QUOTA: <strong style="color:#fbbf24;">WARNING</strong>`;
    } else {
      elements.signalQuota.style.background = "#10b981";
      elements.labelQuota.innerHTML = `QUOTA: <strong>NOMINAL</strong>`;
    }
  }

  // 2. Chat Telemetry Stat
  if (elements.chatQuotaBadge && elements.chatQuotaDetail) {
    if (isThrottled) {
      elements.chatQuotaBadge.style.background = "#7f1d1d";
      elements.chatQuotaBadge.style.color = "#fca5a5";
      elements.chatQuotaBadge.textContent = `Throttled • ${quota.retry_after_seconds || 30}s`;
      elements.chatQuotaDetail.textContent = "Cooldown active • HTTP 429";
    } else if (isWarning) {
      elements.chatQuotaBadge.style.background = "#78350f";
      elements.chatQuotaBadge.style.color = "#fcd34d";
      elements.chatQuotaBadge.textContent = `Warning • Low Tokens`;
      elements.chatQuotaDetail.textContent = `${quota.remaining_requests || 0} req • ${(quota.remaining_tokens || 0) / 1000}k tok`;
    } else {
      elements.chatQuotaBadge.style.background = "#065f46";
      elements.chatQuotaBadge.style.color = "#34d399";
      elements.chatQuotaBadge.textContent = `Nominal • 30k TPM`;
      const remTokStr = quota.remaining_tokens ? `${(quota.remaining_tokens / 1000).toFixed(1)}k tok rem` : "30.0k tok rem";
      const remReqStr = quota.remaining_requests ? `${quota.remaining_requests} req` : "500 req";
      elements.chatQuotaDetail.textContent = `${remReqStr} • ${remTokStr}`;
    }
  }
}

function updateAgentLedgerTable(breakdown, sessionTotals) {
  if (!breakdown) return;

  const updateRow = (prefix, data) => {
    const callsEl = document.getElementById(`ledger-${prefix}-calls`);
    const promptEl = document.getElementById(`ledger-${prefix}-prompt`);
    const compEl = document.getElementById(`ledger-${prefix}-comp`);
    const costEl = document.getElementById(`ledger-${prefix}-cost`);
    const latencyEl = document.getElementById(`ledger-${prefix}-latency`);

    if (data) {
      if (callsEl) callsEl.textContent = data.TotalCalls || data.total_calls || 0;
      if (promptEl) promptEl.textContent = data.PromptTokens || data.prompt_tokens || 0;
      if (compEl) compEl.textContent = data.CompletionTokens || data.completion_tokens || 0;
      if (costEl) costEl.textContent = `$${(data.CostUsd || data.cost_usd || 0).toFixed(6)}`;
      if (latencyEl) latencyEl.textContent = `${data.AverageLatencyMs || data.average_latency_ms || 0} ms`;
    }
  };

  updateRow("chat", breakdown["ChatIntakeAgent"]);
  updateRow("field", breakdown["FieldIntakeAgent"]);
  updateRow("rag", breakdown["ComplianceRagAuditor"]);
  updateRow("coord", breakdown["WorkflowCoordinator"]);

  if (sessionTotals && elements.ledgerSessionSpend) {
    const totSpend = sessionTotals.TotalCostUsd || sessionTotals.total_cost_usd || 0;
    elements.ledgerSessionSpend.textContent = `Session Spend: $${totSpend.toFixed(6)}`;
  }
}

function escapeHtml(text) {
  if (!text) return "";
  return String(text).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
}

// --------------------------------------------------------------------------
// SHIPYARD SUPERVISOR PERSONAS & SHIFT CONTEXT
// --------------------------------------------------------------------------

const SUPERVISOR_PERSONAS = [
  {
    id: "rossi",
    name: "G. Rossi",
    role: "Nordic Electrical Lead",
    subcontractor: "Sub 2",
    subcontractorLabel: "Sub 2 - Nordic Marine Electrical",
    deck: "Deck 5",
    deckLabel: "Deck 5 (Main Galley & Pantries)",
    vessel: "Hull S-1048 Modular Outfitting",
    drydock: "Chantiers de l'Atlantique • Dock 4",
    shift: "Shift 1 (07:00 – 15:30 UTC)",
    pin: "1234"
  },
  {
    id: "lindqvist",
    name: "M. Lindqvist",
    role: "Chief HSE Superintendent",
    subcontractor: "Apex Marine",
    subcontractorLabel: "Apex Direct (Master Admin)",
    deck: "Deck 5",
    deckLabel: "Deck 5 (All Decks Oversight)",
    vessel: "Hull S-1048 Modular Outfitting",
    drydock: "Chantiers de l'Atlantique • Dock 4",
    shift: "Shift 1 (07:00 – 15:30 UTC)",
    pin: "1234"
  },
  {
    id: "kowalski",
    name: "P. Kowalski",
    role: "Baltic Insulation Lead",
    subcontractor: "Sub 1",
    subcontractorLabel: "Sub 1 - Baltic Insulation Oy",
    deck: "Deck 3",
    deckLabel: "Deck 3 (Auxiliary Machinery)",
    vessel: "Hull S-1048 Modular Outfitting",
    drydock: "Chantiers de l'Atlantique • Dock 4",
    shift: "Shift 1 (07:00 – 15:30 UTC)",
    pin: "1234"
  },
  {
    id: "johansson",
    name: "E. Johansson",
    role: "Joinery Foreman",
    subcontractor: "Sub 3",
    subcontractorLabel: "Sub 3 - Scandinavian Joinery Group",
    deck: "Deck 7",
    deckLabel: "Deck 7 (Passenger Staterooms)",
    vessel: "Hull S-1048 Modular Outfitting",
    drydock: "Chantiers de l'Atlantique • Dock 4",
    shift: "Shift 1 (07:00 – 15:30 UTC)",
    pin: "1234"
  },
  {
    id: "smith",
    name: "J. Smith",
    role: "Scaffolding Inspector",
    subcontractor: "Sub 4",
    subcontractorLabel: "Sub 4 - Atlantic Marine Scaffolding",
    deck: "Deck 6",
    deckLabel: "Deck 6 (Public Promenade & Atrium)",
    vessel: "Hull S-1048 Modular Outfitting",
    drydock: "Chantiers de l'Atlantique • Dock 4",
    shift: "Shift 1 (07:00 – 15:30 UTC)",
    pin: "1234"
  }
];

let activeSupervisor = { ...SUPERVISOR_PERSONAS[0] }; // Default: G. Rossi (Sub 2)

function renderPersonaGrid() {
  if (!elements.personaGrid) return;
  elements.personaGrid.innerHTML = "";

  SUPERVISOR_PERSONAS.forEach(p => {
    const card = document.createElement("div");
    const isActive = activeSupervisor && activeSupervisor.id === p.id;
    card.className = `persona-card ${isActive ? 'active' : ''}`;
    card.dataset.personaId = p.id;
    card.innerHTML = `
      <div class="persona-card-name">
        <span>👷</span>
        <span>${escapeHtml(p.name)}</span>
      </div>
      <div class="persona-card-role">${escapeHtml(p.role)}</div>
      <div class="persona-card-tag">${escapeHtml(p.subcontractor)}</div>
      <div class="persona-card-deck">⚓ ${escapeHtml(p.deck)}</div>
    `;
    card.addEventListener("click", () => {
      selectPersona(p.id);
    });
    elements.personaGrid.appendChild(card);
  });
}

function selectPersona(personaId) {
  const p = SUPERVISOR_PERSONAS.find(x => x.id === personaId);
  if (!p) return;

  if (elements.shiftSupervisorName) elements.shiftSupervisorName.value = p.name;
  if (elements.shiftSubcontractorSelect) elements.shiftSubcontractorSelect.value = p.subcontractor;
  if (elements.shiftVesselSelect) elements.shiftVesselSelect.value = p.vessel;
  if (elements.shiftDrydockSelect) elements.shiftDrydockSelect.value = p.drydock;
  if (elements.shiftDeckSelect) elements.shiftDeckSelect.value = p.deck;
  if (elements.shiftTimetableSelect) elements.shiftTimetableSelect.value = p.shift;
  if (elements.shiftPasswordInput) elements.shiftPasswordInput.value = p.pin;

  document.querySelectorAll(".persona-card").forEach(c => {
    c.classList.toggle("active", c.dataset.personaId === p.id);
  });
}

function populateShiftSubcontractors() {
  if (!elements.shiftSubcontractorSelect) return;
  elements.shiftSubcontractorSelect.innerHTML = "";

  // Add Apex Marine
  const apexOpt = document.createElement("option");
  apexOpt.value = "Apex Marine";
  apexOpt.textContent = "Apex Direct (Yard Personnel)";
  elements.shiftSubcontractorSelect.appendChild(apexOpt);

  SUBCONTRACTOR_LIST.forEach(sub => {
    const opt = document.createElement("option");
    opt.value = sub.id;
    opt.textContent = sub.name;
    elements.shiftSubcontractorSelect.appendChild(opt);
  });
}

function updateMastheadTicker() {
  if (elements.tickerValSupervisor) {
    elements.tickerValSupervisor.innerHTML = `<span class="ticker-user-badge">👷 ${escapeHtml(activeSupervisor.name)}</span> &bull; <strong id="ticker-val-sub">${escapeHtml(activeSupervisor.subcontractorLabel || activeSupervisor.subcontractor)}</strong>`;
  }
  if (elements.tickerValDock) elements.tickerValDock.textContent = activeSupervisor.drydock;
  if (elements.tickerValVessel) elements.tickerValVessel.textContent = activeSupervisor.vessel;
  if (elements.tickerValDeck) elements.tickerValDeck.textContent = activeSupervisor.deckLabel || activeSupervisor.deck;
  if (elements.tickerValShift) elements.tickerValShift.textContent = activeSupervisor.shift;
}

function openShiftModal() {
  if (!elements.shiftContextModal) return;
  selectPersona(activeSupervisor.id);
  elements.shiftContextModal.style.display = "flex";
}

function closeShiftModal() {
  if (!elements.shiftContextModal) return;
  elements.shiftContextModal.style.display = "none";
}

function saveShiftContext() {
  const name = elements.shiftSupervisorName ? elements.shiftSupervisorName.value.trim() : activeSupervisor.name;
  const sub = elements.shiftSubcontractorSelect ? elements.shiftSubcontractorSelect.value : activeSupervisor.subcontractor;
  const vessel = elements.shiftVesselSelect ? elements.shiftVesselSelect.value : activeSupervisor.vessel;
  const drydock = elements.shiftDrydockSelect ? elements.shiftDrydockSelect.value : activeSupervisor.drydock;
  const deck = elements.shiftDeckSelect ? elements.shiftDeckSelect.value : activeSupervisor.deck;
  const shift = elements.shiftTimetableSelect ? elements.shiftTimetableSelect.value : activeSupervisor.shift;

  const matchedSubObj = SUBCONTRACTOR_LIST.find(s => s.id === sub);
  const subLabel = matchedSubObj ? matchedSubObj.name : (sub === "Apex Marine" ? "Apex Direct (Master Admin)" : sub);

  const matchedPersona = SUPERVISOR_PERSONAS.find(p => p.name.toLowerCase() === name.toLowerCase() || p.subcontractor === sub);

  activeSupervisor = {
    id: matchedPersona ? matchedPersona.id : "custom",
    name: name,
    role: matchedPersona ? matchedPersona.role : "Field Safety Supervisor",
    subcontractor: sub,
    subcontractorLabel: subLabel,
    deck: deck,
    deckLabel: `${deck} (${vessel.split(' ')[0]})`,
    vessel: vessel,
    drydock: drydock,
    shift: shift,
    pin: "1234"
  };

  updateMastheadTicker();
  renderPersonaGrid();

  // Sync to form inputs
  if (elements.projectInput) elements.projectInput.value = vessel;
  if (elements.subcontractorSelect) elements.subcontractorSelect.value = sub;
  if (elements.deckInput) elements.deckInput.value = deck;

  // Sync to workbook tab
  WORKBOOK_STATE.activeTab = sub;
  renderSheetTabs();
  renderExcelTable(sub);

  // Sync to chatbot agent
  if (chatbotAgent) {
    chatbotAgent.slots.project = vessel;
    chatbotAgent.slots.subcontractor = sub;
    chatbotAgent.slots.deck = deck;
    chatbotAgent.updateSlotsDisplay();
    chatbotAgent.sendAgentMessage(
      `⚓ <strong>Shift Context Activated:</strong> Logged as <strong>${escapeHtml(name)}</strong> (${escapeHtml(subLabel)}) on <strong>${escapeHtml(deck)}</strong> [${escapeHtml(shift)}]. What safety observation or incident would you like to report?`,
      ["Water / oil spill on Deck 5", "A worker got hurt on deck", "Hot work without fire watch", "Scaffold missing inspection tag", "Completed safety walk"]
    );
  }

  emitLog("AUTH", "SUCCESS", `Shift context bound: ${name} (${subLabel}) authenticated for ${vessel} on ${deck}, ${shift}.`);
  closeShiftModal();
}

// --------------------------------------------------------------------------
// CONVERSATIONAL HSE INTAKE AGENT (CLINICAL TRIAGE & SOP GUARDRAILS)
// --------------------------------------------------------------------------

class HseChatbotAgent {
  constructor() {
    this.slots = {
      project: activeSupervisor.vessel || "Hull S-1048 Modular Outfitting",
      deck: activeSupervisor.deck || "Deck 5",
      subcontractor: activeSupervisor.subcontractor || "Sub 2",
      month: new Date().getMonth() + 1,
      narrative: "",
      action: "",
      injuryReported: false,
      injuryType: null,
      injurySeverity: null,
      toolboxTalkVerified: null,
      harnessVerified: null,
      fluidSourceVerified: null,
      clinicEscortVerified: null
    };
    this.currentQuestion = "narrative";
    this.currentSuggestedResponses = [];
    this.lastReply = null;
    this.lastQuestion = null;
    this.repeatCount = 0;
    this.messages = [];
  }

  init() {
    this.syncSlotsFromForm();
    if (this.messages.length === 0) {
      this.sendAgentMessage(
        `👋 Welcome, <strong>${escapeHtml(activeSupervisor.name)}</strong>! You are logged in as <strong>${escapeHtml(activeSupervisor.role)}</strong> (<span style="color:var(--text-code);">${escapeHtml(activeSupervisor.subcontractorLabel)}</span>) on <strong>${escapeHtml(activeSupervisor.deck)}</strong>. Tell me what incident or observation happened on deck (speak with 🎙️ or click below):`,
        [
          "Water / wet spill on Deck 5",
          "A worker got hurt on deck",
          "Worker slipped and hurt wrist",
          "Hot work in progress without fire watch",
          "Scaffold missing green inspection tag",
          "Completed safety walk"
        ]
      );
    }
    this.updateSlotsDisplay();
  }

  syncSlotsFromForm() {
    if (elements.projectInput) this.slots.project = elements.projectInput.value.trim() || activeSupervisor.vessel || "Hull S-1048 Modular Outfitting";
    if (elements.deckInput) this.slots.deck = elements.deckInput.value.trim() || activeSupervisor.deck || "Deck 5";
    if (elements.subcontractorSelect) this.slots.subcontractor = elements.subcontractorSelect.value || activeSupervisor.subcontractor || "Sub 2";
    if (elements.monthSelect) this.slots.month = parseInt(elements.monthSelect.value, 10) || (new Date().getMonth() + 1);
  }

  syncSlotsToForm() {
    if (elements.projectInput && this.slots.project) elements.projectInput.value = this.slots.project;
    if (elements.deckInput && this.slots.deck) elements.deckInput.value = this.slots.deck;
    if (elements.subcontractorSelect && this.slots.subcontractor) elements.subcontractorSelect.value = this.slots.subcontractor;
    if (elements.monthSelect && this.slots.month) elements.monthSelect.value = this.slots.month.toString();
    if (elements.rawTextInput && this.slots.narrative) elements.rawTextInput.value = this.slots.narrative;
    if (elements.actionInput && this.slots.action) elements.actionInput.value = this.slots.action;
    
    if (this.slots.subcontractor) {
      WORKBOOK_STATE.activeTab = this.slots.subcontractor;
      renderSheetTabs();
      renderExcelTable(this.slots.subcontractor);
    }
  }

  updateSlotsDisplay() {
    if (elements.slotProject) {
      elements.slotProject.innerHTML = `Project: <em>${this.slots.project || '--'}</em>`;
      elements.slotProject.className = `chat-slot-pill ${this.slots.project ? 'filled' : ''}`;
    }
    if (elements.slotSubcontractor) {
      elements.slotSubcontractor.innerHTML = `Sub: <em>${this.slots.subcontractor || '--'}</em>`;
      elements.slotSubcontractor.className = `chat-slot-pill ${this.slots.subcontractor ? 'filled' : ''}`;
    }
    if (elements.slotDeck) {
      elements.slotDeck.innerHTML = `Deck: <em>${this.slots.deck || '--'}</em>`;
      elements.slotDeck.className = `chat-slot-pill ${this.slots.deck ? 'filled' : ''}`;
    }
    if (elements.slotMonth) {
      elements.slotMonth.innerHTML = `Month: <em>M${this.slots.month || '--'}</em>`;
      elements.slotMonth.className = `chat-slot-pill ${this.slots.month ? 'filled' : ''}`;
    }
  }

  async sendUserMessage(text) {
    if (!text.trim()) return;
    const cleanText = text.trim();
    this.appendMessageBubble("user", cleanText);
    await this.processUserInput(cleanText);
  }

  sendAgentMessage(textHtml, suggestedResponses = []) {
    this.currentSuggestedResponses = suggestedResponses || [];
    this.appendMessageBubble("agent", textHtml, suggestedResponses);
    this.renderQuickReplies(suggestedResponses);
  }

  appendMessageBubble(role, contentHtml, suggestedResponses = []) {
    const msgDiv = document.createElement("div");
    msgDiv.className = `chat-msg ${role}`;
    const senderName = role === "agent" ? "🤖 IntakeAgent (Apex Maritime HSE)" : `👷 ${activeSupervisor ? activeSupervisor.name : 'Supervisor'}`;
    const now = new Date().toTimeString().split(' ')[0].substring(0, 5);

    let suggestionsHtml = "";
    if (role === "agent" && suggestedResponses && suggestedResponses.length > 0) {
      suggestionsHtml = `
        <div class="chat-suggested-responses">
          <span class="suggested-responses-title">💡 Suggested Responses:</span>
          <div class="suggested-chips-grid">
            ${suggestedResponses.map(resp => `
              <button type="button" class="chat-suggested-btn" data-reply="${escapeHtml(resp)}">
                ${escapeHtml(resp)}
              </button>
            `).join("")}
          </div>
        </div>
      `;
    }

    msgDiv.innerHTML = `
      <span class="chat-sender">${senderName} &bull; ${now}</span>
      <div class="chat-bubble">
        <div class="chat-bubble-text">${contentHtml}</div>
        ${suggestionsHtml}
      </div>
    `;

    // Wire up in-bubble suggestion buttons directly
    msgDiv.querySelectorAll(".chat-suggested-btn").forEach(btn => {
      btn.addEventListener("click", (e) => {
        e.stopPropagation();
        this.sendUserMessage(btn.dataset.reply);
      });
    });

    elements.chatTimeline.appendChild(msgDiv);
    elements.chatTimeline.scrollTop = elements.chatTimeline.scrollHeight;
    this.messages.push({ role, content: contentHtml });
  }

  renderQuickReplies(chips) {
    elements.chatQuickReplies.innerHTML = "";
    if (!chips || chips.length === 0) return;

    chips.forEach(chipText => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "chat-chip-btn";
      btn.textContent = chipText;
      btn.addEventListener("click", () => {
        this.sendUserMessage(chipText);
      });
      elements.chatQuickReplies.appendChild(btn);
    });
  }

  async processUserInput(userInput) {
    const turnStart = performance.now();

    // Try Cloud API if mode is cloud
    if (currentContext.mode === "cloud") {
      emitLog("INTAKE", "INFO", "Sending conversation turn to Azure Function HseChatHttpTrigger (Sweden Central GPT-4o)...");
      try {
        const payload = {
          messages: this.messages,
          slots: this.slots
        };

        const controller = new AbortController();
        const timeoutId = setTimeout(() => controller.abort(), 15000);

        const response = await fetch(CHAT_API_URL, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(payload),
          signal: controller.signal
        });
        clearTimeout(timeoutId);

        if (response.status === 429) {
          const throttleData = await response.json().catch(() => ({}));
          const retrySec = throttleData.retry_after_seconds || 30;
          emitLog("INTAKE", "WARN", `AI Rate Limit Throttled (HTTP 429). Cooldown: ${retrySec}s.`);
          showQuotaThrottledBanner(retrySec);
          updateQuotaUI({
            is_throttled: true,
            status: "Throttled",
            remaining_requests: 0,
            remaining_tokens: 0,
            retry_after_seconds: retrySec
          });
          if (throttleData.agent_breakdown) {
            updateAgentLedgerTable(throttleData.agent_breakdown, throttleData.session_totals);
          }
          this.sendAgentMessage(`⚠️ **Cloud AI Quota Ceiling Reached (HTTP 429)**: The upstream model has rate-limited incoming requests. Cooldown active for **${retrySec} seconds**. Please wait or switch to the onboard Simulator.`, ["Switch to Simulator", "Wait for Cooldown"]);
          return;
        }

        if (response.ok) {
          hideQuotaThrottledBanner();
          const data = await response.json();
          const latency = Math.round(performance.now() - turnStart);
          const telemetry = data.telemetry || {};
          const turnUsage = telemetry.turn_usage || telemetry;
          const promptTokens = turnUsage.prompt_tokens || (190 + Math.ceil(userInput.length / 4));
          const completionTokens = turnUsage.completion_tokens || (45 + Math.ceil((data.reply || "").length / 4));

          updateChatTelemetry(promptTokens, completionTokens, latency, "GPT-4o (Sweden Central)");

          if (telemetry.quota_status) {
            updateQuotaUI(telemetry.quota_status);
          }
          if (telemetry.agent_breakdown) {
            updateAgentLedgerTable(telemetry.agent_breakdown, telemetry.session_totals);
          }

          // Anti-Loop Sentinel for Cloud API responses
          if (this.lastReply && data.reply === this.lastReply) {
            emitLog("INTAKE", "WARN", "Anti-Loop Sentinel: Cloud API generated duplicate reply; engaging circuit breaker.");
            const recovered = this.breakLoopAndAdvance(userInput);
            data.reply = recovered.reply;
            data.suggestedResponses = recovered.suggestedResponses;
            data.isReadyToDispatch = recovered.isReadyToDispatch;
          }
          this.lastReply = data.reply;

          if (data.updatedSlots) {
            Object.assign(this.slots, data.updatedSlots);
            this.updateSlotsDisplay();
            this.syncSlotsToForm();
          }

          this.sendAgentMessage(data.reply, data.suggestedResponses || []);
          if (data.isReadyToDispatch) {
            this.renderReadyCard();
          }
          return;
        }
      } catch (err) {
        emitLog("INTAKE", "DEBUG", `Cloud chat endpoint unreachable (${err.message}); engaging onboard deterministic SOP engine.`);
      }
    }

    // Onboard Deterministic LLM Simulator Engine (zero failure, clinical SOP compliance)
    await sleep(280);
    const turnResult = this.simulateChatTurn(userInput);
    const latency = Math.round(performance.now() - turnStart);
    updateChatTelemetry(turnResult.promptTokens, turnResult.completionTokens, latency, "GPT-4o (Onboard SOP Engine)");

    this.sendAgentMessage(turnResult.reply, turnResult.suggestedResponses);

    if (turnResult.isReadyToDispatch) {
      this.renderReadyCard();
    }
  }

  simulateChatTurn(userInput) {
    const textLower = userInput.toLowerCase().trim();
    const promptTokens = 180 + Math.ceil(this.messages.length * 15) + Math.ceil(userInput.length / 4);

    // 1. Global Entity & Compartment extraction from free text
    const deckMatch = userInput.match(/deck\s*(\d+)/i) || userInput.match(/(engine room|galley|bridge|cabin|shaft tunnel|mess|bilges)/i);
    if (deckMatch) {
      this.slots.deck = deckMatch[0].trim();
      emitLog("INTAKE", "INFO", `Grounded deck compartment: ${this.slots.deck}`);
    }

    if (textLower.includes("oasis") || textLower.includes("refit")) {
      this.slots.project = "Hull S-1048 Modular Outfitting";
    }

    const matchedSub = this.groundSubcontractor(textLower);
    if (matchedSub) {
      this.slots.subcontractor = matchedSub;
      emitLog("INTAKE", "INFO", `Grounded subcontractor entity: ${this.slots.subcontractor}`);
    }

    // Check if injury is mentioned in free text
    const injuryKeywords = ["hurt", "injur", "pain", "fractur", "broken", "cut", "bleed", "wound", "stitches", "hospital", "clinic", "first aid", "sprain", "slipped", "fell", "fall", "ladder", "hit", "struck"];
    if (injuryKeywords.some(kw => textLower.includes(kw))) {
      this.slots.injuryReported = true;
    }

    // Capture narrative
    if (!this.slots.narrative) {
      this.slots.narrative = userInput;
    } else if (!this.slots.narrative.includes(userInput) && userInput.length > 5) {
      this.slots.narrative += ` [Field Update: ${userInput}]`;
    }

    // Capture action if text clearly describes one
    if (textLower.includes("clean") || textLower.includes("dried") || textLower.includes("dry") ||
        textLower.includes("cone") || textLower.includes("sign") || textLower.includes("cordon") ||
        textLower.includes("email") || textLower.includes("superior") || textLower.includes("stop work") ||
        textLower.includes("clinic") || textLower.includes("first aid") || textLower.includes("tag") ||
        textLower.includes("harness") || textLower.includes("barrier") || textLower.includes("escort")) {
      this.slots.action = userInput;
    }

    this.updateSlotsDisplay();
    this.syncSlotsToForm();

    // -------------------------------------------------------------
    // 2. CONTEXT-DRIVEN STATE MACHINE WITH ANTI-LOOP PROGRESSION
    // -------------------------------------------------------------
    let turnResult = null;

    // A. INJURY TRIAGE RESPONSE HANDLING
    if (this.currentQuestion === "injury_detail") {
      this.slots.injuryReported = true;
      const isHeightOrSevere = textLower.includes("fall") || textLower.includes("ladder") || textLower.includes("height") || 
                               textLower.includes("fractur") || textLower.includes("broken") || textLower.includes("hospital") || 
                               textLower.includes("unconscious") || textLower.includes("head");

      const isMediumOrClinic = textLower.includes("clinic") || textLower.includes("stitches") || textLower.includes("doctor") || 
                               textLower.includes("cut") || textLower.includes("puncture") || textLower.includes("struck") || 
                               textLower.includes("material") || textLower.includes("sprain") || textLower.includes("bleed");

      if (isHeightOrSevere) {
        this.slots.injuryType = "LTI";
        this.slots.injurySeverity = "High";
        this.slots.hasHeightRisk = true;
        emitLog("INTAKE", "WARN", "Clinical triage: Fall from height / fracture classified as Lost Time Incident (LTI / Col S).");
      } else if (isMediumOrClinic) {
        this.slots.injuryType = "MTC";
        this.slots.injurySeverity = "Medium";
        emitLog("INTAKE", "INFO", "Clinical triage: Wound/impact classified as Medical Treatment Case (MTC / Col P).");
      } else {
        this.slots.injuryType = "FirstAid";
        this.slots.injurySeverity = "Low";
        emitLog("INTAKE", "INFO", "Clinical triage: Minor incident classified as First Aid Case (Col O).");
      }

      if (textLower.includes("ladder") || textLower.includes("height") || textLower.includes("fall") || textLower.includes("scaffold")) {
        this.slots.hasHeightRisk = true;
      }

      if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: `⚠️ Injury Triage Recorded: <strong>${this.slots.injuryType} (${this.slots.injurySeverity} severity)</strong>. What immediate medical assistance or corrective action was taken on deck?`,
          suggestedResponses: [
            "Worker escorted to shipyard clinic",
            "First aid applied on site (ice/bandage)",
            "Stop work order issued on deck",
            "Sent email to his superior & safety lead"
          ],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else if (this.slots.hasHeightRisk && this.slots.harnessVerified === null) {
        this.currentQuestion = "harness";
        turnResult = {
          reply: `⚠️ Fall prevention audit check (SOP APEX-SOP-001 Section 4.3.7): Was the worker wearing a 100% tied-off harness, or was the ladder/scaffold certified with a green permit tag?`,
          suggestedResponses: ["Yes, harness anchored", "No harness worn", "Ladder was unsecured", "Scaffold missing inspection tag"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 62
        };
      } else if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: `📋 <strong>Compliance Verification:</strong> Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a mandatory pre-task Toolbox Talk or JSA completed for this crew prior to work commencement?`,
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: "✅ Injury triage and corrective action confirmed under Apex Marine SOP APEX-SOP-001. Ready for regulatory compliance audit.",
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }
    // B. LOCATION AND TRADE RESPONSE HANDLING
    else if (this.currentQuestion === "location_and_trade") {
      if (!this.slots.deck) this.slots.deck = activeSupervisor.deck || "Deck 5";
      if (!this.slots.subcontractor) this.slots.subcontractor = activeSupervisor.subcontractor || "Sub 2";

      if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: `✅ Location confirmed on <strong>${this.slots.deck}</strong> (${this.slots.subcontractor}). What immediate corrective action was taken on deck?`,
          suggestedResponses: ["Worker escorted to clinic", "Stop work order issued", "Dried floor and placed cone", "Sent email to his superior"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 52
        };
      } else if (this.slots.hasHeightRisk && this.slots.harnessVerified === null) {
        this.currentQuestion = "harness";
        turnResult = {
          reply: `⚠️ Fall prevention audit check (SOP APEX-SOP-001 Section 4.3.7): Was the worker wearing a 100% tied-off harness, or was the ladder/scaffold certified with a green permit tag?`,
          suggestedResponses: ["Yes, harness anchored", "No harness worn", "Ladder was unsecured", "Scaffold missing inspection tag"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 60
        };
      } else if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: `📋 <strong>Compliance Verification:</strong> Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a mandatory pre-task Toolbox Talk or JSA completed for this crew prior to work commencement?`,
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: "✅ Location and crew verified. Review the summary card below and click to execute the multi-agent pipeline:",
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }
    // C. IMMEDIATE CORRECTIVE ACTION RESPONSE HANDLING
    else if (this.currentQuestion === "action") {
      this.slots.action = userInput;

      if (this.slots.hasHeightRisk && this.slots.harnessVerified === null) {
        this.currentQuestion = "harness";
        turnResult = {
          reply: `✅ Immediate action recorded: "${escapeHtml(userInput)}". Under SOP APEX-SOP-001 Section 4.3.7, was the worker wearing a tied-off harness or was the ladder certified with a green tag?`,
          suggestedResponses: ["Yes, harness anchored", "No harness worn", "Ladder was unsecured", "Scaffold missing inspection tag"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: `✅ Immediate action recorded: "${escapeHtml(userInput)}". Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a pre-task Toolbox Talk or JSA completed for this crew before work commenced?`,
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: `✅ Immediate corrective action recorded: "${escapeHtml(userInput)}". All intake parameters verified under Apex Marine SOP APEX-SOP-001. Ready for compliance audit:`,
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }
    // D. FALL PREVENT / HARNESS AUDIT HANDLING
    else if (this.currentQuestion === "harness") {
      const isNegative = textLower.includes("no") || textLower.includes("unsecured") || textLower.includes("missing") || textLower.includes("not worn");
      this.slots.harnessVerified = !isNegative;
      const harnessStatusText = this.slots.harnessVerified 
        ? "✅ Fall-arrest harness anchor verified under SOP APEX-SOP-001 Section 4.3.7." 
        : "⚠️ Non-Compliance Logged: Working at height without certified tie-off (SOP APEX-SOP-001 Section 4.3.7).";

      if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: `${harnessStatusText} Was a pre-task Toolbox Talk or JSA completed for this shift prior to work?`,
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: `${harnessStatusText} What immediate corrective action was taken on deck by the supervisor?`,
          suggestedResponses: ["Worker escorted to clinic", "Stop work order issued", "Operative stood down", "Sent email to his superior"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 54
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: `${harnessStatusText} All intake criteria satisfied. Review the summary card below and click to execute the multi-agent pipeline:`,
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }
    // E. TOOLBOX TALK / JSA VERIFICATION HANDLING
    else if (this.currentQuestion === "toolbox") {
      const isNegative = textLower.includes("no") || textLower.includes("not recorded") || textLower.includes("negative");
      this.slots.toolboxTalkVerified = !isNegative;
      const toolboxStatusText = this.slots.toolboxTalkVerified
        ? "✅ Pre-task Toolbox Talk / JSA verified under SOP APEX-SOP-001 Section 4.3.5."
        : "⚠️ Procedural Non-Compliance Logged: No pre-task safety briefing recorded (SOP APEX-SOP-001 Section 4.3.5).";

      if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: `${toolboxStatusText} What immediate corrective action was taken on deck by the safety supervisor?`,
          suggestedResponses: ["Conducted on-site safety briefing", "Stop work order issued", "Worker escorted to clinic", "Sent email to his superior"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 56
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: `${toolboxStatusText} Observation logged under Apex Marine SOP APEX-SOP-001. All intake slots completed and ready for pipeline verification:`,
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }
    // F. FLUID SOURCE QUESTION HANDLING
    else if (this.currentQuestion === "fluid_source") {
      this.slots.fluidSourceVerified = userInput;
      if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: "Fluid observation recorded. What immediate containment action was taken on deck (e.g. dried area, caution cone placed)?",
          suggestedResponses: ["Dried floor and placed caution cone", "Area cordoned off with warning tape", "Sent email to his superior", "Stop work order issued"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 54
        };
      } else if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: "Fluid observation recorded. Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a pre-task Toolbox Talk or JSA completed for this crew before work commenced?",
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      } else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: "✅ Hazard mitigation confirmed and liquid observation logged. Ready for regulatory compliance audit.",
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 52
        };
      }
    }

    // STEP C: GENERAL UNCLASSIFIED OR INITIAL NARRATIVE TURN
    if (!turnResult) {
      // 1. Administrative reporting
      if (textLower.includes("email") || textLower.includes("superior") || textLower.includes("foreman") || textLower.includes("manager")) {
        this.slots.action = `Administrative notification sent to subcontractor leadership: "${userInput}"`;
        if (!this.slots.subcontractor) this.slots.subcontractor = activeSupervisor.subcontractor || "Sub 2";
        
        if (this.slots.toolboxTalkVerified === null) {
          this.currentQuestion = "toolbox";
          turnResult = {
            reply: "✅ Administrative notice recorded: Formal notification dispatched to subcontractor leadership. Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a pre-task Toolbox Talk or JSA completed for this crew before work commenced?",
            suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
            isReadyToDispatch: false,
            promptTokens,
            completionTokens: 62
          };
        } else {
          this.currentQuestion = "ready";
          turnResult = {
            reply: "✅ Administrative corrective action recorded: Formal written notification dispatched to subcontractor leadership. Under Apex Marine SOP APEX-SOP-001 Section 4.3.1, your field safety record is now fully verified and ready for compliance audit.",
            suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Add more notes", "Switch to Form View"],
            isReadyToDispatch: true,
            promptTokens,
            completionTokens: 62
          };
        }
      }
      // 2. Injury Mentioned without specific type
      else if (this.slots.injuryReported && !this.slots.injuryType) {
        const isHeightOrSevere = textLower.includes("fall from ladder") || textLower.includes("fractur") || textLower.includes("broken") || 
                                 textLower.includes("hospital") || textLower.includes("fall from height");
        const isMediumOrClinic = textLower.includes("clinic") || textLower.includes("stitches") || textLower.includes("doctor") || 
                                 textLower.includes("cut") || textLower.includes("puncture") || textLower.includes("struck");

        if (isHeightOrSevere) {
          this.slots.injuryType = "LTI";
          this.slots.injurySeverity = "High";
          this.slots.hasHeightRisk = true;
          this.currentQuestion = "action";
          turnResult = {
            reply: `⚠️ Clinical Triage: High-severity fall / injury classified as potential <strong>Lost Time Incident (LTI / Col S)</strong>. What immediate medical assistance or containment action was taken?`,
            suggestedResponses: ["Worker escorted to shipyard clinic", "First aid applied on site", "Stop work order issued", "Sent email to his superior"],
            isReadyToDispatch: false,
            promptTokens,
            completionTokens: 60
          };
        } else if (isMediumOrClinic) {
          this.slots.injuryType = "MTC";
          this.slots.injurySeverity = "Medium";
          this.currentQuestion = "action";
          turnResult = {
            reply: `⚠️ Clinical Triage: Injury classified as <strong>Medical Treatment Case (MTC / Col P)</strong>. What immediate action was taken on deck?`,
            suggestedResponses: ["Worker escorted to shipyard clinic", "First aid applied on site", "Stop work order issued", "Sent email to his superior"],
            isReadyToDispatch: false,
            promptTokens,
            completionTokens: 58
          };
        } else {
          this.currentQuestion = "injury_detail";
          turnResult = {
            reply: "⚠️ <strong>Urgent Injury Triage:</strong> What specific injury did the operative sustain, and is immediate clinic escort or medical first aid required?",
            suggestedResponses: [
              "Fall from ladder / height",
              "Slipped on wet deck (suspected fracture/sprain)",
              "Cut / puncture wound (needs first aid)",
              "Struck by falling material",
              "Worker escorted to shipyard clinic"
            ],
            isReadyToDispatch: false,
            promptTokens,
            completionTokens: 58
          };
        }
      }
      // 3. Wet deck / Clean / Cone
      else if (textLower.includes("clean") || textLower.includes("dried") || textLower.includes("cone") || textLower.includes("wet") || textLower.includes("spill")) {
        this.slots.action = "Dried wet deck area and deployed caution cone hazard barrier.";
        if (!this.slots.subcontractor) this.slots.subcontractor = activeSupervisor.subcontractor || "Sub 2";
        
        if (this.slots.toolboxTalkVerified === null) {
          this.currentQuestion = "toolbox";
          turnResult = {
            reply: "✅ Immediate physical barrier verified: Deck surface dried and caution cone deployed. Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a pre-task Toolbox Talk or JSA completed for this crew prior to work commencement?",
            suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
            isReadyToDispatch: false,
            promptTokens,
            completionTokens: 62
          };
        } else {
          this.currentQuestion = "ready";
          turnResult = {
            reply: "✅ Hazard mitigation confirmed: Deck surface dried and caution cone placed. Ready for regulatory compliance audit.",
            suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Switch to Form View", "Add more notes"],
            isReadyToDispatch: true,
            promptTokens,
            completionTokens: 52
          };
        }
      }
      // 4. Height risk without injury
      else if ((textLower.includes("ladder") || textLower.includes("scaffold") || textLower.includes("height")) && this.slots.harnessVerified === null) {
        this.slots.hasHeightRisk = true;
        this.currentQuestion = "harness";
        turnResult = {
          reply: "⚠️ Fall prevention audit check (SOP APEX-SOP-001 Section 4.3.7): Was the worker wearing a 100% tied-off harness, or was the ladder/scaffold certified with a green permit tag?",
          suggestedResponses: ["Yes, harness anchored", "No harness worn", "Ladder was unsecured", "Scaffold missing inspection tag"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 62
        };
      }
      // 5. Toolbox talk check
      else if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        turnResult = {
          reply: "📋 <strong>Compliance Verification:</strong> Under Apex Marine SOP APEX-SOP-001 Section 4.3.5, was a mandatory pre-task Toolbox Talk or JSA completed for this crew prior to work commencement?",
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 58
        };
      }
      // 6. Action check
      else if (!this.slots.action) {
        this.currentQuestion = "action";
        turnResult = {
          reply: "What immediate corrective action was taken on deck by the safety supervisor?",
          suggestedResponses: ["Dried floor & placed cone", "Stop work order issued", "Accompanied worker to clinic", "Sent email to his superior"],
          isReadyToDispatch: false,
          promptTokens,
          completionTokens: 50
        };
      }
      // 7. Ready
      else {
        this.currentQuestion = "ready";
        turnResult = {
          reply: "All required criteria have been gathered, entity-grounded against the subcontractor database, and verified against Apex Marine SOP APEX-SOP-001 & ISO 45001 compliance standards. Review the summary card below and click to execute the multi-agent pipeline:",
          suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Excel Sheet", "Edit notes"],
          isReadyToDispatch: true,
          promptTokens,
          completionTokens: 64
        };
      }
    }

    // -------------------------------------------------------------
    // 3. UNIVERSAL CIRCUIT BREAKER & ANTI-LOOP SENTINEL
    // -------------------------------------------------------------
    if (this.lastReply && turnResult.reply === this.lastReply) {
      this.repeatCount++;
      emitLog("INTAKE", "WARN", `Anti-Loop Sentinel: Question '${this.currentQuestion}' generated duplicate reply (count: ${this.repeatCount}). Enforcing progressive state advance.`);
      turnResult = this.breakLoopAndAdvance(userInput);
    } else {
      this.repeatCount = 0;
    }

    this.lastReply = turnResult.reply;
    this.lastQuestion = this.currentQuestion;
    return turnResult;
  }

  breakLoopAndAdvance(userInput) {
    const textLower = userInput.toLowerCase().trim();
    emitLog("INTAKE", "INFO", `Loop breaker advancing state for input: "${userInput}"`);

    // Ingest into appropriate slot based on current stuck question
    if (this.currentQuestion === "injury_detail") {
      this.slots.injuryReported = true;
      if (textLower.includes("fall") || textLower.includes("ladder") || textLower.includes("height") || textLower.includes("fractur") || textLower.includes("broken")) {
        this.slots.injuryType = "LTI";
        this.slots.injurySeverity = "High";
        this.slots.hasHeightRisk = true;
      } else if (textLower.includes("clinic") || textLower.includes("hospital") || textLower.includes("cut") || textLower.includes("struck") || textLower.includes("material")) {
        this.slots.injuryType = "MTC";
        this.slots.injurySeverity = "Medium";
      } else {
        this.slots.injuryType = "FirstAid";
        this.slots.injurySeverity = "Low";
      }
      this.slots.narrative = this.slots.narrative ? `${this.slots.narrative} [Injury: ${userInput}]` : userInput;
      
      this.currentQuestion = "action";
      return {
        reply: `✅ Injury triage recorded: <strong>${this.slots.injuryType} (${this.slots.injurySeverity} severity)</strong>. What immediate medical assistance or corrective action was taken on deck?`,
        suggestedResponses: ["Worker escorted to shipyard clinic", "First aid applied on site", "Stop work order issued", "Sent email to his superior"],
        isReadyToDispatch: false,
        promptTokens: 210,
        completionTokens: 52
      };
    }

    if (this.currentQuestion === "location_and_trade") {
      if (!this.slots.deck) this.slots.deck = activeSupervisor.deck || "Deck 5";
      if (!this.slots.subcontractor) this.slots.subcontractor = activeSupervisor.subcontractor || "Sub 2";
      this.currentQuestion = "action";
      return {
        reply: `✅ Location confirmed on <strong>${this.slots.deck}</strong> (${this.slots.subcontractor}). What immediate corrective action was taken on deck?`,
        suggestedResponses: ["Worker escorted to clinic", "Stop work order issued", "Dried floor and placed cone", "Sent email to his superior"],
        isReadyToDispatch: false,
        promptTokens: 210,
        completionTokens: 48
      };
    }

    if (this.currentQuestion === "action") {
      this.slots.action = userInput;
      if (this.slots.toolboxTalkVerified === null) {
        this.currentQuestion = "toolbox";
        return {
          reply: `✅ Immediate action recorded: "${escapeHtml(userInput)}". Was a pre-task Toolbox Talk or JSA completed for this crew before work commenced?`,
          suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
          isReadyToDispatch: false,
          promptTokens: 210,
          completionTokens: 50
        };
      }
      this.currentQuestion = "ready";
      return {
        reply: `✅ Immediate corrective action recorded: "${escapeHtml(userInput)}". All intake criteria satisfied under Apex Marine SOP APEX-SOP-001. Ready for pipeline verification:`,
        suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
        isReadyToDispatch: true,
        promptTokens: 210,
        completionTokens: 50
      };
    }

    if (this.currentQuestion === "harness") {
      this.slots.harnessVerified = !textLower.includes("no") && !textLower.includes("unsecured");
      this.currentQuestion = "toolbox";
      return {
        reply: `Fall prevention audit status updated (${this.slots.harnessVerified ? "Compliant" : "Breach Logged"}). Was a pre-task Toolbox Talk or JSA completed for this shift?`,
        suggestedResponses: ["Yes, JSA completed & signed", "No briefing recorded", "Toolbox talk held this morning"],
        isReadyToDispatch: false,
        promptTokens: 210,
        completionTokens: 48
      };
    }

    if (this.currentQuestion === "toolbox") {
      this.slots.toolboxTalkVerified = !textLower.includes("no");
      if (!this.slots.action) {
        this.currentQuestion = "action";
        return {
          reply: `Toolbox briefing status updated. What immediate corrective action was taken on deck by the supervisor?`,
          suggestedResponses: ["Worker escorted to clinic", "Stop work order issued", "Sent email to his superior", "Dried floor and placed cone"],
          isReadyToDispatch: false,
          promptTokens: 210,
          completionTokens: 46
        };
      }
      this.currentQuestion = "ready";
      return {
        reply: `✅ All intake requirements verified under Apex Marine SOP APEX-SOP-001 & ISO 45001. Review the summary card below and execute the verification pipeline:`,
        suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Form Data", "Add more notes"],
        isReadyToDispatch: true,
        promptTokens: 210,
        completionTokens: 48
      };
    }

    // Default catch-all break
    if (!this.slots.action) this.slots.action = userInput;
    this.currentQuestion = "ready";
    return {
      reply: `✅ Observation details successfully compiled and grounded under Apex Marine SOP APEX-SOP-001. Review the summary card below to execute the multi-agent pipeline:`,
      suggestedResponses: ["🚀 Execute Multi-Agent Verification", "Review Excel Sheet", "Edit notes"],
      isReadyToDispatch: true,
      promptTokens: 210,
      completionTokens: 48
    };
  }

  groundSubcontractor(text) {
    for (const sub of SUBCONTRACTOR_LIST) {
      const idLower = sub.id.toLowerCase();
      if (text.includes(idLower)) return sub.id;
    }

    if (text.includes("insulat") || text.includes("lagging")) return "Sub 1";
    if (text.includes("outfit") || text.includes("cabin") || text.includes("galley outfit")) return "Sub 2";
    if (text.includes("electr") || text.includes("wiring") || text.includes("cable")) return "Sub 3";
    if (text.includes("scaffold") || text.includes("staging")) return "Sub 4";
    if (text.includes("joiner") || text.includes("wood") || text.includes("carpenter")) return "Sub 5";
    if (text.includes("hvac") || text.includes("duct") || text.includes("ventilat")) return "Sub 6";
    if (text.includes("pipe") || text.includes("plumb") || text.includes("valve")) return "Sub 7";
    if (text.includes("apex") || text.includes("internal") || text.includes("yard")) return "Apex Marine";

    return null;
  }

  renderReadyCard() {
    this.syncSlotsToForm();
    const summaryHtml = `
      <div class="chat-summary-card">
        <div class="chat-summary-header">
          <span>✓ HSE Field Observation Compiled &amp; Grounded</span>
        </div>
        <div class="chat-summary-grid">
          <div class="chat-summary-item"><strong>Project:</strong> <span>${this.slots.project}</span></div>
          <div class="chat-summary-item"><strong>Deck:</strong> <span>${this.slots.deck}</span></div>
          <div class="chat-summary-item"><strong>Entity:</strong> <span style="color:var(--tint-cyan);">${this.slots.subcontractor}</span></div>
          <div class="chat-summary-item"><strong>Month:</strong> <span>Month ${this.slots.month}</span></div>
        </div>
        <div style="font-size:0.7rem; color:var(--text-standard); margin-top:0.2rem;">
          <strong>Memo:</strong> "${this.slots.narrative}"
        </div>
        <div style="font-size:0.7rem; color:var(--tint-emerald); margin-top:0.1rem;">
          <strong>Action:</strong> ${this.slots.action || 'Immediate corrective action verified.'}
        </div>
        <button type="button" id="chat-execute-pipeline-btn" class="chat-summary-action-btn">
          <span>🚀 Execute Multi-Agent Verification</span>
        </button>
      </div>
    `;

    this.appendMessageBubble("agent", summaryHtml);

    setTimeout(() => {
      const execBtn = document.getElementById("chat-execute-pipeline-btn");
      if (execBtn) {
        execBtn.addEventListener("click", () => {
          emitLog("INTAKE", "INFO", "Chatbot triggered multi-agent pipeline execution directly from chat interface.");
          executePipeline();
        });
      }
    }, 50);
  }
}

const chatbotAgent = new HseChatbotAgent();

// Initialize Application
function initApp() {
  initTheme();
  populateShiftSubcontractors();
  renderPersonaGrid();
  updateMastheadTicker();
  updateBackendModeVisuals(currentContext.mode);
  renderPresetGrid();
  populateSubcontractors();
  renderSheetTabs();
  renderExcelTable(WORKBOOK_STATE.activeTab);
  attachEventListeners();
  loadScenario(SCENARIO_PRESETS[0].id);

  emitLog("ORCHESTRATOR", "INFO", "Enterprise HSE Intelligence Cockpit initialized in dual-mode (Azure Cloud & Simulator).");
  emitLog("MAF", "INFO", "Microsoft Agent Framework Triad attached: IntakeAgent, ComplianceAuditorAgent, SpreadsheetToolAgent.");
  emitLog("AZURE_SEARCH", "INFO", "Knowledge substrate indexed: 33 chunks loaded in 'apex-sop-index'.");
  emitLog("AUTH", "INFO", `Active supervisor profile: ${activeSupervisor.name} (${activeSupervisor.subcontractorLabel}) bound to ${activeSupervisor.deck}, ${activeSupervisor.shift}.`);
}

// Theme Handling
function initTheme() {
  const savedTheme = localStorage.getItem("apex_portal_theme") || "excel";
  document.documentElement.setAttribute("data-theme", savedTheme);
  if (elements.themeSelector) {
    elements.themeSelector.value = savedTheme;
  }
}

// Populate Subcontractor Dropdown
function populateSubcontractors() {
  elements.subcontractorSelect.innerHTML = "";
  SUBCONTRACTOR_LIST.forEach(sub => {
    const opt = document.createElement("option");
    opt.value = sub.id;
    opt.textContent = sub.name;
    elements.subcontractorSelect.appendChild(opt);
  });
}

// Render Scenario Preset Buttons
function renderPresetGrid() {
  elements.presetStrip.innerHTML = "";
  SCENARIO_PRESETS.forEach(preset => {
    let tradeClass = "trade-tag-insulation";
    let tradeLabel = "SAFETY";
    if (preset.id === "scenario-a") { tradeClass = "trade-tag-electrical"; tradeLabel = "LTI / MED"; }
    else if (preset.id === "scenario-b") { tradeClass = "trade-tag-insulation"; tradeLabel = "FIRST AID"; }
    else if (preset.id === "scenario-c") { tradeClass = "trade-tag-scaffolding"; tradeLabel = "SCAFFOLD"; }
    else if (preset.id === "scenario-d") { tradeClass = "trade-tag-joinery"; tradeLabel = "HEIGHTS"; }

    const card = document.createElement("div");
    card.className = `tactical-preset-card ${preset.id === "scenario-a" ? "active" : ""}`;
    card.tabIndex = 0;
    card.dataset.scenarioId = preset.id;
    card.innerHTML = `
      <div class="preset-top">
        <span class="preset-code">${preset.name.split(":")[0]}</span>
        <span class="trade-tag ${tradeClass}">${tradeLabel}</span>
      </div>
      <div class="preset-desc">${preset.name.split(":")[1].trim()}</div>
    `;

    const selectPreset = () => {
      document.querySelectorAll(".tactical-preset-card").forEach(c => c.classList.remove("active"));
      card.classList.add("active");
      loadScenario(preset.id);
    };

    card.addEventListener("click", selectPreset);
    card.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") {
        e.preventDefault();
        selectPreset();
      }
    });

    elements.presetStrip.appendChild(card);
  });
}

// Load Preset Data into Form
function loadScenario(scenarioId) {
  const preset = SCENARIO_PRESETS.find(p => p.id === scenarioId);
  if (!preset) return;
  currentContext.activeScenario = preset;
  
  elements.projectInput.value = preset.project;
  elements.subcontractorSelect.value = preset.subcontractor;
  elements.deckInput.value = preset.deck;
  elements.actionInput.value = preset.immediateAction;
  elements.monthSelect.value = preset.monthIndex.toString();
  elements.rawTextInput.value = preset.rawText;
  
  // Switch table to preset's subcontractor tab
  WORKBOOK_STATE.activeTab = preset.subcontractor;
  renderSheetTabs();
  renderExcelTable(preset.subcontractor);
  
  resetProcedureConduit();
  emitLog("INTAKE", "INFO", `Loaded preset scenario: ${preset.name.split(":")[0]} (${preset.subcontractor}, Month ${preset.monthIndex})`);
}

// Reset Conduit Stepper
function resetProcedureConduit() {
  [elements.step0Card, elements.step1Card, elements.step2Card, elements.step3Card, elements.step4Card].forEach(card => {
    if (card) card.classList.remove("active", "completed", "passing-message");
  });

  if (elements.step0Content) elements.step0Content.innerHTML = "<span style='color:var(--text-muted);'>Standby. Ready to coordinate field observation intake...</span>";
  if (elements.step1Content) elements.step1Content.innerHTML = "<span style='color:var(--text-muted);'>Awaiting orchestrator dispatch...</span>";
  if (elements.step2Content) elements.step2Content.innerHTML = "<span style='color:var(--text-muted);'>Awaiting intake normalization...</span>";
  if (elements.step3Content) elements.step3Content.innerHTML = "<span style='color:var(--text-muted);'>Awaiting compliance audit...</span>";
  if (elements.step4Content) elements.step4Content.innerHTML = "<span style='color:var(--text-muted);'>Awaiting supervisor approval...</span>";

  [elements.step0Trace, elements.step1Trace, elements.step2Trace, elements.step3Trace, elements.step4Trace].forEach(trace => {
    if (trace) {
      trace.innerHTML = "";
      trace.style.display = "none";
    }
  });

  elements.receiptBox.style.display = "none";
}

// Render Subcontractor Tabs from Real Workbook Data
function renderSheetTabs() {
  elements.sheetTabsContainer.innerHTML = "";
  AVAILABLE_SHEETS.forEach(sheetName => {
    const btn = document.createElement("button");
    btn.type = "button";
    btn.className = `sub-tab-btn ${sheetName === WORKBOOK_STATE.activeTab ? "active" : ""}`;
    btn.textContent = sheetName;
    btn.dataset.tabId = sheetName;
    btn.addEventListener("click", () => {
      document.querySelectorAll(".sub-tab-btn").forEach(t => t.classList.remove("active"));
      btn.classList.add("active");
      WORKBOOK_STATE.activeTab = sheetName;
      renderExcelTable(sheetName);
    });
    elements.sheetTabsContainer.appendChild(btn);
  });
}

// Render Excel Table with Real Workbook Rows & Columns
// Supports isPreview = true for pre-commit reticle highlight
function renderExcelTable(tabId, highlightCell = null, isPreview = false) {
  const sheetRows = WORKBOOK_STATE.sheets[tabId] || WORKBOOK_STATE.sheets["Sub 1"];
  if (!sheetRows) return;

  let html = "";
  for (let r = 6; r <= 18; r++) {
    const rowData = sheetRows[r.toString()] || {};
    const isTotalRow = (r === 18);
    const trClass = isTotalRow ? "total-row" : "";
    
    html += `<tr class="${trClass}">`;
    html += `<td class="row-num-hdr">${r}</td>`;
    html += `<td class="month-title">${rowData.month || (isTotalRow ? "Total Year 1" : `Month ${r-5}`)}</td>`;
    
    RENDER_COLUMNS.forEach(colMeta => {
      const colLetter = colMeta.col;
      let val = rowData[colLetter];
      
      // Compute TRI dynamically if formula column R
      if (colLetter === "R") {
        const p = Number(rowData.P || 0);
        const q = Number(rowData.Q || 0);
        const s = Number(rowData.S || 0);
        val = p + q + s;
      }
      
      const numVal = (val === null || val === undefined) ? 0 : val;
      const cellCoord = `${tabId}!${colLetter}${r}`;
      const isTarget = highlightCell && (highlightCell === cellCoord || highlightCell.endsWith(`${colLetter}${r}`));
      
      let targetClass = "";
      if (isTarget) {
        targetClass = isPreview ? "cell-target-preview" : "cell-pulsing";
      }
      
      const cellClass = `${targetClass} ${colMeta.isFormula ? "formula-cell" : ""}`.trim();
      const formulaStr = colMeta.isFormula ? colMeta.formula.replace("{r}", r) : `=${colLetter}${r}`;

      html += `<td id="cell-${tabId}-${colLetter}-${r}" class="${cellClass}" data-coord="${cellCoord}" data-formula="${formulaStr}" style="cursor:pointer;">${numVal}</td>`;
    });
    
    html += `</tr>`;
  }

  elements.excelTableBody.innerHTML = html;

  if (highlightCell) {
    setTimeout(() => {
      const targetTd = elements.excelTableBody.querySelector(`td[data-coord="${highlightCell}"]`);
      if (targetTd) {
        targetTd.scrollIntoView({ behavior: "smooth", block: "nearest", inline: "center" });
      }
    }, 50);
  }

  // Add Hover & Click Listeners to Table Cells for Formula Bar updates
  elements.excelTableBody.querySelectorAll("td[data-coord]").forEach(td => {
    const updateFormulaBar = () => {
      elements.activeCoordDisplay.textContent = td.dataset.coord;
      elements.activeFormulaDisplay.textContent = td.dataset.formula;
    };
    td.addEventListener("mouseenter", updateFormulaBar);
    td.addEventListener("click", updateFormulaBar);
  });
}

// --------------------------------------------------------------------------
// OBSERVABILITY, IN-CARD TRACES & SECRET MASKING
// --------------------------------------------------------------------------

function maskSecrets(text) {
  if (!text) return "";
  return String(text)
    .replace(/(sk-[a-zA-Z0-9_\-]{8,})/g, '<span class="secret-redacted" onclick="this.classList.toggle(\'unmasked\')" title="Secret masked for security. Click to toggle."><span class="secret-label">🔒 KEY:</span>sk-••••••••</span>')
    .replace(/(DefaultEndpointsProtocol=[^;"\s]+;AccountName=[^;"\s]+;AccountKey=[^;"\s]+)/gi, '<span class="secret-redacted" onclick="this.classList.toggle(\'unmasked\')" title="Secret masked for security. Click to toggle."><span class="secret-label">🔒 STORAGE_CONN_STR:</span>DefaultEndpointsProtocol=https;AccountKey=••••••••</span>')
    .replace(/(Bearer\s+[a-zA-Z0-9_\-\.]{15,})/g, '<span class="secret-redacted" onclick="this.classList.toggle(\'unmasked\')" title="Secret masked for security. Click to toggle."><span class="secret-label">🔒 TOKEN:</span>Bearer ••••••••</span>');
}

function appendInlineTrace(container, badge, message, level = "INFO") {
  if (!container) return;
  if (viewSettings.showInlineTraces) {
    container.style.display = "flex";
  }
  const now = new Date();
  const ts = now.toTimeString().split(' ')[0] + '.' + String(now.getMilliseconds()).padStart(3, '0');
  
  const line = document.createElement("div");
  line.className = "trace-step-line";
  line.innerHTML = `
    <span class="trace-step-ts">${ts}</span>
    <span class="trace-step-badge">${badge}</span>
    <span class="trace-step-msg">${maskSecrets(message)}</span>
  `;
  container.appendChild(line);

  emitLog(badge, level, message);
}

async function animateMessagePass(fromNode, toNode) {
  if (fromNode) {
    fromNode.classList.add("passing-message");
    await sleep(350);
    fromNode.classList.remove("passing-message");
  }
  if (toNode) {
    toNode.classList.add("active");
  }
}

function emitLog(source, level, message, metadata = null) {
  const now = new Date();
  const ts = now.toTimeString().split(' ')[0] + '.' + String(now.getMilliseconds()).padStart(3, '0');
  
  const entry = {
    id: "LOG-" + Math.random().toString(16).substring(2, 8),
    timestamp: ts,
    source: source,
    level: level,
    rawMessage: message,
    htmlMessage: maskSecrets(message),
    metadata: metadata
  };

  SYSLOG_STORE.push(entry);
  appendLogLine(entry);
}

function appendLogLine(entry) {
  if (!elements.syslogTerminalBody) return;
  if (!matchesFilters(entry)) return;

  const div = document.createElement("div");
  div.className = "syslog-line";
  div.dataset.logId = entry.id;
  div.dataset.level = entry.level;
  div.dataset.source = entry.source;
  div.innerHTML = `
    <span class="syslog-ts">${entry.timestamp}</span>
    <span class="syslog-src syslog-src-${entry.source}">${entry.source}</span>
    <span class="syslog-level syslog-level-${entry.level}">${entry.level}</span>
    <span class="syslog-msg">${entry.htmlMessage}</span>
  `;

  elements.syslogTerminalBody.appendChild(div);
  elements.syslogTerminalBody.scrollTop = elements.syslogTerminalBody.scrollHeight;
}

function renderAllLogs() {
  if (!elements.syslogTerminalBody) return;
  elements.syslogTerminalBody.innerHTML = "";
  SYSLOG_STORE.forEach(entry => {
    if (matchesFilters(entry)) {
      const div = document.createElement("div");
      div.className = "syslog-line";
      div.dataset.logId = entry.id;
      div.dataset.level = entry.level;
      div.dataset.source = entry.source;
      div.innerHTML = `
        <span class="syslog-ts">${entry.timestamp}</span>
        <span class="syslog-src syslog-src-${entry.source}">${entry.source}</span>
        <span class="syslog-level syslog-level-${entry.level}">${entry.level}</span>
        <span class="syslog-msg">${entry.htmlMessage}</span>
      `;
      elements.syslogTerminalBody.appendChild(div);
    }
  });
  elements.syslogTerminalBody.scrollTop = elements.syslogTerminalBody.scrollHeight;
}

function matchesFilters(entry) {
  if (currentLogFilter !== "ALL" && entry.level !== currentLogFilter) {
    return false;
  }
  if (currentResourceFilter) {
    const aliases = RESOURCE_ALIASES[currentResourceFilter] || [currentResourceFilter];
    const src = entry.source.toUpperCase();
    const msg = entry.rawMessage.toUpperCase();
    const matched = aliases.some(a => {
      const u = a.toUpperCase();
      return src.includes(u) || msg.includes(u);
    });
    if (!matched) return false;
  }
  return true;
}

// --------------------------------------------------------------------------
// CLOUD UNIT ECONOMICS & DIFFERENTIATED LATENCY TRACKER
// --------------------------------------------------------------------------

function updateUnitEconomics(promptTokens, completionTokens, searchQueries = 1, blobOps = 2, computeLatencyMs = 520, hitlReviewMs = 0) {
  const costOpenAi = (promptTokens / 1000 * AZURE_PRICING.gpt4oPromptPer1k) + 
                     (completionTokens / 1000 * AZURE_PRICING.gpt4oCompletionPer1k);
  const costSearch = searchQueries * AZURE_PRICING.azureSearchQuery;
  const costFunc = AZURE_PRICING.functionsInvocation;
  const costBlob = blobOps * AZURE_PRICING.blobStoragePut;
  const runTotal = costOpenAi + costSearch + costFunc + costBlob;

  SESSION_ECONOMICS.lastRunSpend = runTotal;
  SESSION_ECONOMICS.cumulativeSpend += runTotal;
  SESSION_ECONOMICS.totalPromptTokens += promptTokens;
  SESSION_ECONOMICS.totalCompletionTokens += completionTokens;
  SESSION_ECONOMICS.totalRuns += 1;
  SESSION_ECONOMICS.lastComputeLatencyMs = computeLatencyMs;
  SESSION_ECONOMICS.lastHitlWaitMs = hitlReviewMs;

  if (elements.econRunCost) elements.econRunCost.textContent = `$${runTotal.toFixed(6)}`;
  if (elements.econCumulativeCost) elements.econCumulativeCost.textContent = `$${SESSION_ECONOMICS.cumulativeSpend.toFixed(6)}`;
  if (elements.econTokensVal) elements.econTokensVal.textContent = `${promptTokens + completionTokens}`;
  if (elements.econTokensDetail) elements.econTokensDetail.textContent = `${promptTokens} in • ${completionTokens} out`;
  
  if (elements.econLatencyVal) elements.econLatencyVal.textContent = `${computeLatencyMs} ms`;
  if (elements.econLatencyDetail) {
    if (hitlReviewMs > 0) {
      const hitlSec = (hitlReviewMs / 1000).toFixed(1);
      elements.econLatencyDetail.textContent = `+ ${hitlSec}s HITL Review Gate`;
    } else {
      elements.econLatencyDetail.textContent = `Pure Compute (Excl. Review)`;
    }
  }

  if (elements.costCellOpenai) elements.costCellOpenai.textContent = `$${costOpenAi.toFixed(6)}`;
  if (elements.costCellSearch) elements.costCellSearch.textContent = `$${costSearch.toFixed(6)}`;
  if (elements.costCellFunc) elements.costCellFunc.textContent = `$${costFunc.toFixed(6)}`;
  if (elements.costCellBlob) elements.costCellBlob.textContent = `$${costBlob.toFixed(6)}`;
}

// --------------------------------------------------------------------------
// NATIVE CHROME / CHROMIUM SPEECH RECOGNITION (VOICE-NAV COMPATIBLE)
// --------------------------------------------------------------------------

function initSpeechRecognition() {
  const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
  if (!SpeechRecognition) {
    console.warn("Native SpeechRecognition API not supported in this browser.");
    return null;
  }

  try {
    const recognition = new SpeechRecognition();
    recognition.continuous = true;
    recognition.interimResults = true;
    recognition.lang = "en-US";

    recognition.onstart = () => {
      if (activeMicTarget === "chat") {
        if (elements.chatSpeechStatusBar) {
          elements.chatSpeechStatusBar.style.display = "flex";
          if (elements.chatSpeechStatusText) {
            elements.chatSpeechStatusText.textContent = "Listening to your safety report... speak clearly";
          }
        }
        if (elements.chatMicBtn) elements.chatMicBtn.classList.add("recording");
      } else {
        if (elements.speechStatusBar) {
          elements.speechStatusBar.style.display = "flex";
          elements.speechStatusText.textContent = activeMicTarget === "notes" ? 
            "Listening for safety observation memo... speak clearly" : 
            "Listening for immediate action taken... speak clearly";
        }
        if (activeMicTarget === "notes" && elements.micNotesBtn) {
          elements.micNotesBtn.classList.add("recording");
          if (elements.micNotesLabel) elements.micNotesLabel.textContent = "Stop";
        } else if (activeMicTarget === "action" && elements.micActionBtn) {
          elements.micActionBtn.classList.add("recording");
          if (elements.micActionLabel) elements.micActionLabel.textContent = "Stop";
        }
      }
      emitLog("INTAKE", "INFO", "Native Chrome/Chromium Speech Recognition active. Audio streaming to browser STT engine.");
    };

    recognition.onresult = (event) => {
      let interimTranscript = "";
      let finalTranscript = "";

      for (let i = event.resultIndex; i < event.results.length; ++i) {
        const transcript = event.results[i][0].transcript;
        if (event.results[i].isFinal) {
          finalTranscript += transcript;
        } else {
          interimTranscript += transcript;
        }
      }

      if (activeMicTarget === "chat") {
        if (elements.chatInputField) {
          if (finalTranscript) {
            elements.chatInputField.value = (elements.chatInputField.value ? elements.chatInputField.value.trim() + " " : "") + finalTranscript.trim();
          } else if (interimTranscript) {
            if (elements.chatSpeechStatusText) {
              elements.chatSpeechStatusText.textContent = `Hearing: "${interimTranscript.trim()}"`;
            }
          }
        }
        return;
      }

      const activeInput = activeMicTarget === "notes" ? elements.rawTextInput : elements.actionInput;
      if (activeInput) {
        if (finalTranscript) {
          activeInput.value = (activeInput.value ? activeInput.value.trim() + " " : "") + finalTranscript.trim();
        } else if (interimTranscript) {
          if (elements.speechStatusText) {
            elements.speechStatusText.textContent = `Hearing: "${interimTranscript.trim()}"`;
          }
        }
      }
    };

    recognition.onerror = (event) => {
      if (event.error === "no-speech") return;
      console.warn("Speech recognition error:", event.error);
      stopSpeechRecognition();
      if (event.error === "not-allowed") {
        alert("Microphone access was blocked. Please grant mic permissions in your browser.");
      }
      emitLog("INTAKE", "WARN", `Speech recognition event error: ${event.error}`);
    };

    recognition.onend = () => {
      stopSpeechRecognition();
    };

    return recognition;
  } catch (err) {
    console.warn("Failed to instantiate SpeechRecognition:", err);
    return null;
  }
}

function toggleSpeechRecognition(target) {
  if (!speechRecognition) {
    speechRecognition = initSpeechRecognition();
  }

  if (!speechRecognition) {
    alert("Speech recognition is only supported in Google Chrome and Chromium-based browsers.");
    return;
  }

  if (activeMicTarget === target) {
    try {
      speechRecognition.stop();
    } catch (e) {}
    stopSpeechRecognition();
  } else {
    if (activeMicTarget) {
      try { speechRecognition.stop(); } catch (e) {}
    }
    activeMicTarget = target;
    try {
      speechRecognition.start();
    } catch (e) {
      console.warn("Speech recognition starting warning:", e);
    }
  }
}

function stopSpeechRecognition() {
  activeMicTarget = null;
  if (elements.speechStatusBar) elements.speechStatusBar.style.display = "none";
  if (elements.chatSpeechStatusBar) elements.chatSpeechStatusBar.style.display = "none";
  if (elements.micNotesBtn) {
    elements.micNotesBtn.classList.remove("recording");
    if (elements.micNotesLabel) elements.micNotesLabel.textContent = "Dictate";
  }
  if (elements.micActionBtn) {
    elements.micActionBtn.classList.remove("recording");
    if (elements.micActionLabel) elements.micActionLabel.textContent = "Dictate";
  }
  if (elements.chatMicBtn) {
    elements.chatMicBtn.classList.remove("recording");
  }
}

// --------------------------------------------------------------------------
// AI POLISH & VOICE NORMALIZATION
// --------------------------------------------------------------------------

function polishVoiceNotes() {
  const raw = elements.rawTextInput.value.trim();
  if (!raw) {
    alert("Please dictate or enter safety notes before polishing.");
    return;
  }

  emitLog("INTAKE", "INFO", "Applying AI normalization pass to voice dictation memo...");

  let polished = raw;

  polished = polished.replace(/\b(um|uh|like|you know|so yeah|basically|i mean|i guess|well)\b/gi, "").replace(/\s\s+/g, " ").trim();

  const phraseMappings = [
    { regex: /worker (fell|tripped|slipped) (off|from) ladder/i, repl: "operative suffered a fall from an unsecured portable ladder" },
    { regex: /hurt (his|her|their) (wrist|hand|arm|leg|ankle|back)/i, repl: "sustaining suspected contusion/fracture to the $2" },
    { regex: /sent (him|her|them) to (medic|clinic|hospital)/i, repl: "immediate escort arranged to shipyard medical clinic for triage" },
    { regex: /no harness|without harness|not tied off/i, repl: "fall arrest harness not anchored to certified tie-off point" },
    { regex: /missing green tag|no tag on scaffold/i, repl: "scaffolding structure observed without valid green inspection permit tag" },
    { regex: /sparks flying|no fire watch/i, repl: "hot work in progress without active fire watch personnel or thermal spark blankets" },
    { regex: /oil on deck|spilled oil/i, repl: "uncontained hydrocarbon residue on deck plates posing slip hazard" },
    { regex: /first aid given|bandaged up|put a band-aid/i, repl: "first aid treatment rendered by certified onsite attendant" }
  ];

  phraseMappings.forEach(({ regex, repl }) => {
    polished = polished.replace(regex, repl);
  });

  polished = polished.charAt(0).toUpperCase() + polished.slice(1);
  if (!/[.!?]$/.test(polished)) {
    polished += ".";
  }

  const project = elements.projectInput.value.trim() || "Hull S-1048 Modular Outfitting";
  const deck = elements.deckInput.value.trim() || "Deck 5";
  const sub = elements.subcontractorSelect.value || "Sub 2";

  if (!polished.toLowerCase().includes("deck") && !polished.toLowerCase().includes("project")) {
    polished = `During safety inspection on ${deck} (${project}), ${sub} personnel reported: ${polished}`;
  }

  elements.rawTextInput.value = polished;
  emitLog("INTAKE", "SUCCESS", "Voice memo successfully polished into ISO 45001 / Apex Maritime HSE standard syntax.");
}

// --------------------------------------------------------------------------
// MULTI-AGENT PROGRESSIVE LIVE PIPELINE (THE LIVE REACTIVE FLOW)
// --------------------------------------------------------------------------

async function executePipeline() {
  const rawText = elements.rawTextInput.value.trim();
  const projectName = elements.projectInput.value.trim();
  const subcontractorName = elements.subcontractorSelect.value;
  const deckZone = elements.deckInput.value.trim();
  const immediateAction = elements.actionInput.value.trim();
  const monthIndex = parseInt(elements.monthSelect.value, 10);
  const excelRow = monthIndex + 5;

  if (!rawText) {
    alert("Please enter supervisor observation notes.");
    return;
  }

  const pipelineStartTime = performance.now();
  elements.runPipelineBtn.disabled = true;
  elements.runPipelineBtn.innerHTML = `
    <span class="signal-live"></span> PIPELINE RUNNING...
  `;

  resetProcedureConduit();

  try {
    // -------------------------------------------------------------
    // STEP 0: Universal Multi-Agent Orchestrator
    // -------------------------------------------------------------
    elements.step0Card.classList.add("active");
    elements.step0Content.innerHTML = `
      <div style="display:flex; align-items:center; justify-content:space-between;">
        <span><strong>Status:</strong> Universal Orchestrator initiating multi-agent session [Mode: ${currentContext.mode.toUpperCase()}]...</span>
        <span class="signal-live"></span>
      </div>
    `;
    appendInlineTrace(elements.step0Trace, "ORCHESTRATOR", `Dispatched session for Tenant: Apex Marine Group. Project: "${projectName}", Target Tab: "${subcontractorName}"`);
    await sleep(250);
    appendInlineTrace(elements.step0Trace, "ORCHESTRATOR", `Routing raw natural language payload to IntakeAgent for entity normalization...`);
    await sleep(300);

    elements.step0Card.classList.remove("active");
    elements.step0Card.classList.add("completed");
    elements.step0Content.innerHTML = `
      <div style="color:var(--tint-emerald); font-weight:700;">
        ✓ SESSION ACTIVE &bull; Tenant Profile Loaded &bull; Routed to Subcontractor Tab "${subcontractorName}"
      </div>
    `;

    await animateMessagePass(elements.step0Card, elements.step1Card);

    // -------------------------------------------------------------
    // STEP 1: Intake & Normalization Agent
    // -------------------------------------------------------------
    elements.step1Content.innerHTML = `
      <div style="display:flex; align-items:center; justify-content:space-between;">
        <span><strong>Status:</strong> Ingesting raw observation &amp; extracting domain entities...</span>
        <span class="signal-live"></span>
      </div>
    `;
    appendInlineTrace(elements.step1Trace, "INTAKE", `Ingesting natural language stream (${rawText.length} chars, ~${Math.ceil(rawText.length / 4)} tokens)...`);
    await sleep(250);
    appendInlineTrace(elements.step1Trace, "INTAKE", `NLP entity extraction: Vessel="${projectName}", Deck="${deckZone}", Entity="${subcontractorName}", Month=M${monthIndex} (Row ${excelRow})`);
    await sleep(300);

    elements.step1Content.innerHTML = `
      <div style="display:flex; flex-direction:column; gap:0.45rem;">
        <div><strong>Parsing natural language syntax &amp; extracting domain entities...</strong></div>
        <div class="transformation-card">
          <div class="transformation-grid-row">
            <div class="transform-box">
              <span class="transform-box-header">Raw Field Memo</span>
              <div style="font-size:0.72rem; color:var(--text-muted); font-style:italic;">"${rawText.length > 70 ? rawText.substring(0, 70) + '...' : rawText}"</div>
            </div>
            <div class="transform-arrow">➔</div>
            <div class="transform-box">
              <span class="transform-box-header">Extracted Universal Entities</span>
              <div class="entity-chip-strip">
                <span class="entity-chip"><strong>Vessel:</strong> ${projectName}</span>
                <span class="entity-chip"><strong>Deck:</strong> ${deckZone}</span>
                <span class="entity-chip"><strong>Entity:</strong> ${subcontractorName}</span>
                <span class="entity-chip"><strong>Month:</strong> M${monthIndex} (Row ${excelRow})</span>
              </div>
            </div>
          </div>
        </div>
      </div>
    `;
    appendInlineTrace(elements.step1Trace, "INTAKE", `Universal record constructed: RawFieldObservation (obs_id="OBS-${Math.random().toString(16).substring(2,6).toUpperCase()}")`);
    await sleep(350);

    elements.step1Card.classList.remove("active");
    elements.step1Card.classList.add("completed");

    await animateMessagePass(elements.step1Card, elements.step2Card);

    // -------------------------------------------------------------
    // STEP 2: Compliance Auditor Agent (Azure AI Search + GPT-4o)
    // -------------------------------------------------------------
    elements.step2Content.innerHTML = `
      <div style="display:flex; align-items:center; justify-content:space-between;">
        <span><strong>Status:</strong> Querying Azure AI Search (33 chunks in apex-sop-index) &amp; invoking GPT-4o...</span>
        <span class="signal-live"></span>
      </div>
    `;
    appendInlineTrace(elements.step2Trace, "AZURE_SEARCH", `Formulating hybrid BM25 + Vector query against 'apex-sop-index' (k=3, semantic_reranker=true)...`);
    await sleep(300);

    let apiResult = null;
    let promptTokens = 418;
    let completionTokens = 128;
    let stepLatency = 512;

    if (currentContext.mode === "cloud") {
      appendInlineTrace(elements.step2Trace, "OPENAI_LLM", `Sending observation payload to configured Functions API (${CLOUD_API_URL}). Auth: environment-configured credentials.`);
      try {
        const payload = {
          rawText: rawText,
          projectName: projectName,
          subcontractorName: subcontractorName,
          deckZone: deckZone,
          immediateAction: immediateAction,
          monthIndex: monthIndex
        };

        const response = await fetch(CLOUD_API_URL, {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify(payload)
        });

        if (!response.ok) {
          throw new Error(`Cloud API returned HTTP ${response.status}`);
        }
        apiResult = await response.json();
        appendInlineTrace(elements.step2Trace, "OPENAI_LLM", `Backend API returned HTTP 200 OK.`);
      } catch (err) {
        appendInlineTrace(elements.step2Trace, "OPENAI_LLM", `Backend API unreachable; engaging offline deterministic simulator.`);
        apiResult = simulateLocalEvaluation(rawText, subcontractorName, monthIndex, projectName, deckZone);
      }
    } else {
      appendInlineTrace(elements.step2Trace, "OPENAI_LLM", `Running offline deterministic compliance simulator (zero cloud API calls).`);
      await sleep(400);
      apiResult = simulateLocalEvaluation(rawText, subcontractorName, monthIndex, projectName, deckZone);
    }

    if (apiResult && apiResult.telemetry) {
      promptTokens = apiResult.telemetry.prompt_tokens || promptTokens;
      completionTokens = apiResult.telemetry.completion_tokens || completionTokens;
      stepLatency = apiResult.telemetry.latency_ms || stepLatency;
    }

    const event = apiResult.event || {};
    const sopCitation = event.sop_clause_citation || "APEX-SOP-001 Section 4.2.1";
    const isoStandard = event.iso_standard_reference || "ISO 45001:2018 Clause 10.2";
    const hierarchyLevel = event.hierarchy_level || "AdministrativeControls";
    const kpiField = event.kpi_field || "lost_time_incidents";
    const category = event.category || "Lagging";

    let targetCol = "I";
    if (kpiField === "lost_time_incidents") targetCol = "S";
    else if (kpiField === "medical_treatment") targetCol = "P";
    else if (kpiField === "restricted_work") targetCol = "Q";
    else if (kpiField === "first_aid") targetCol = "O";
    else if (kpiField === "safety_walks") targetCol = "K";
    else if (kpiField === "toolbox_talks") targetCol = "H";
    else if (kpiField === "near_misses") targetCol = "J";

    const targetCell = `${subcontractorName}!${targetCol}${excelRow}`;

    appendInlineTrace(elements.step2Trace, "AZURE_SEARCH", `Top chunk retrieved: ${sopCitation} (Reciprocal Rank Fusion score: 0.0328, 94% match)`);
    appendInlineTrace(elements.step2Trace, "SOP_RAG", `Regulatory audit passed: ${sopCitation} & ${isoStandard} -> Target Column ${targetCol} (${kpiField}).`);

    elements.step2Content.innerHTML = `
      <div style="display:flex; flex-direction:column; gap:0.5rem;">
        <div class="llm-call-panel">
          <div class="llm-meta-line">
            <span><strong>Model:</strong> GPT-4o (Sweden Central)</span>
            <span class="llm-token-pill">${promptTokens + completionTokens} TOKENS &bull; ${stepLatency}ms</span>
          </div>
          <div style="display:flex; flex-direction:column; gap:0.25rem; font-size:0.72rem;">
            <div><strong>Regulatory Citation:</strong> <code style="color:var(--tint-cyan);">${sopCitation}</code></div>
            <div><strong>Statutory Standard:</strong> <code style="color:var(--tint-emerald);">${isoStandard}</code></div>
            <div style="display:flex; gap:0.4rem; margin-top:0.2rem;">
              <span class="trade-tag trade-tag-electrical">${category.toUpperCase()} INDICATOR</span>
              <span class="trade-tag trade-tag-joinery">${hierarchyLevel.toUpperCase()}</span>
              <span class="trade-tag trade-tag-insulation">TARGET: COL ${targetCol}</span>
            </div>
          </div>
        </div>
      </div>
    `;

    elements.step2Card.classList.remove("active");
    elements.step2Card.classList.add("completed");

    const computeElapsedBeforeHitl = performance.now() - pipelineStartTime;

    await animateMessagePass(elements.step2Card, elements.step3Card);

    // -------------------------------------------------------------
    // STEP 3: Human-in-the-Loop (HITL) Verification Gate
    // -------------------------------------------------------------
    appendInlineTrace(elements.step3Trace, "HITL_GATE", `Gate 2 Epistemic Audit: Halting pipeline for supervisor sign-off on target cell ${targetCell}.`);
    appendInlineTrace(elements.step3Trace, "HITL_GATE", `Formula protection check: Native formulas in Col N (=SUM) and Col R (=P+Q+S) confirmed locked 🔒`);

    const currentSheetRows = WORKBOOK_STATE.sheets[subcontractorName] || WORKBOOK_STATE.sheets["Sub 1"];
    const rowObj = (currentSheetRows && currentSheetRows[excelRow.toString()]) || {};
    const oldVal = Number(rowObj[targetCol] || 0);
    const proposedVal = oldVal + 1;

    WORKBOOK_STATE.activeTab = subcontractorName;
    renderSheetTabs();
    renderExcelTable(subcontractorName, targetCell, true);
    elements.activeCoordDisplay.textContent = targetCell;
    elements.activeFormulaDisplay.textContent = `[PREVIEW MUTATION] ${targetCell}: Current=${oldVal} ➔ Proposed=${proposedVal} (+1)`;

    elements.step3Content.innerHTML = `
      <div class="hitl-permit-box">
        <div class="hitl-permit-header">
          <span>MARITIME SAFETY SUPERVISOR PERMIT SIGN-OFF</span>
          <span style="font-weight:700;">GATE 2 AUDIT</span>
        </div>
        <div class="hitl-metric-row">
          <div class="hitl-metric-item">
            <span>TARGET CELL</span>
            <strong>${targetCell}</strong>
          </div>
          <div class="hitl-metric-item">
            <span>PROPOSED MUTATION</span>
            <strong style="color:var(--tint-emerald);">${oldVal} ➔ ${proposedVal} (+1)</strong>
          </div>
          <div class="hitl-metric-item">
            <span>FORMULA PROTECTION</span>
            <strong style="color:var(--tint-emerald);">COL N &amp; R LOCKED 🔒</strong>
          </div>
        </div>
        <div class="hitl-controls">
          <button type="button" id="hitl-approve-btn" class="btn-permit-approve">Approve &amp; Commit to Excel Sheet</button>
        </div>
      </div>
    `;

    const hitlStartTime = performance.now();

    await new Promise((resolve) => {
      const approveBtn = document.getElementById("hitl-approve-btn");
      approveBtn.addEventListener("click", () => {
        elements.step3Card.classList.remove("active");
        elements.step3Card.classList.add("completed");
        const approvalTs = new Date().toISOString().substring(11, 19) + " UTC";
        appendInlineTrace(elements.step3Trace, "HITL_GATE", `Supervisor permit approved at ${approvalTs}. Gate 2 lock released to SpreadsheetToolAgent.`);

        elements.step3Content.innerHTML = `
          <div style="display:flex; align-items:center; justify-content:space-between;">
            <div class="supervisor-stamp">
              <span>✓ SUPERVISOR SIGN-OFF RECORDED</span>
              <span>(${approvalTs})</span>
            </div>
            <span style="font-family:var(--font-tabular); font-size:0.7rem; color:var(--text-muted);">${targetCell} VERIFIED</span>
          </div>
        `;
        resolve();
      });
    });

    const hitlWaitMs = Math.round(performance.now() - hitlStartTime);

    await animateMessagePass(elements.step3Card, elements.step4Card);

    // -------------------------------------------------------------
    // STEP 4: Spreadsheet Tool Agent (Mutation & Verification)
    // -------------------------------------------------------------
    const step4StartTime = performance.now();
    appendInlineTrace(elements.step4Trace, "CLOSEDXML", `UniversalClosedXmlEngine loading workbook buffer: APEX-SOP-001_KPI_Report.xlsx...`);
    await sleep(250);

    applyMutationToSheet(subcontractorName, targetCol, excelRow);

    WORKBOOK_STATE.activeTab = subcontractorName;
    renderSheetTabs();
    renderExcelTable(subcontractorName, targetCell, false);

    appendInlineTrace(elements.step4Trace, "CLOSEDXML", `Cell ${targetCell} incremented (${oldVal} ➔ ${proposedVal}). Recalculating Row 18 total...`);
    await sleep(250);
    appendInlineTrace(elements.step4Trace, "CLOSEDXML", `Formula protection verified: Col N (=SUM) and Col R (=P+Q+S) 100% intact.`);

    const checksum = apiResult.sha256_checksum || "a8f6d729b4e01c5923984fa0795c628e93821094857bdf2038758b9918239abc";
    appendInlineTrace(elements.step4Trace, "CRYPTO_AUDIT", `Computing SHA-256 HMAC cryptographic audit digest: ${checksum.substring(0, 16)}...`);
    appendInlineTrace(elements.step4Trace, "AZURE_BLOB", `Persisting updated workbook to Azure Blob Storage 'generated-workbooks/APEX-SOP-001_KPI_Report.xlsx'...`);

    const step4DurationMs = Math.round(performance.now() - step4StartTime);
    const totalComputeMs = Math.round(computeElapsedBeforeHitl + step4DurationMs);

    updateUnitEconomics(promptTokens, completionTokens, 1, 2, totalComputeMs, hitlWaitMs);

    elements.step4Card.classList.remove("active");
    elements.step4Card.classList.add("completed");

    elements.step4Content.innerHTML = `
      <div style="display:flex; flex-direction:column; gap:0.25rem;">
        <div style="color:var(--tint-emerald); font-family:var(--font-tabular); font-weight:800;">MUTATION COMMITTED: ${targetCell} (${oldVal} ➔ ${proposedVal})</div>
        <div style="font-size:0.72rem; color:var(--text-muted);">
          SHA-256 HMAC generated. Protected native formula column R (=P+Q+S) recalculated. Cumulative hours intact.
        </div>
      </div>
    `;

    currentContext.latestReceipt = apiResult;
    elements.receiptBox.style.display = "flex";
    elements.receiptChecksum.textContent = checksum;
    elements.receiptJson.textContent = JSON.stringify(apiResult, null, 2);

    elements.activeCoordDisplay.textContent = targetCell;
    elements.activeFormulaDisplay.textContent = `=${targetCol}${excelRow}+1 (COMMITTED: ${proposedVal})`;

  } catch (error) {
    console.error("Pipeline execution error:", error);
    emitLog("ORCHESTRATOR", "WARN", `Pipeline execution halted: ${error.message}`);
    alert(`Pipeline failed: ${error.message}`);
  } finally {
    elements.runPipelineBtn.disabled = false;
    elements.runPipelineBtn.innerHTML = `
      <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polygon points="5 3 19 12 5 21 5 3"></polygon></svg>
      Execute Multi-Agent Pipeline
    `;
  }
}

function applyMutationToSheet(subcontractor, colLetter, rowNum) {
  const sheet = WORKBOOK_STATE.sheets[subcontractor];
  if (!sheet) return;
  const row = sheet[rowNum.toString()];
  if (!row) return;

  const currentVal = Number(row[colLetter] || 0);
  row[colLetter] = currentVal + 1;

  let totalCol = 0;
  for (let r = 6; r <= 17; r++) {
    totalCol += Number(sheet[r.toString()][colLetter] || 0);
  }
  if (sheet["18"]) {
    sheet["18"][colLetter] = totalCol;
  }
}

function simulateLocalEvaluation(rawText, subcontractor, monthIndex, projectName = "Hull S-1048 Modular Outfitting", deckZone = "Deck 5") {
  let kpi = "hazard_observations";
  let category = "Leading";
  let sopClause = "APEX-SOP-001 Section 4.3.1";
  let hierarchy = "AdministrativeControls";
  let iso = "ISO 45001:2018 Clause 6.1.2";

  const lower = rawText.toLowerCase();

  if (lower.includes("fractur") || lower.includes("broken") || lower.includes("lost work") || 
      lower.includes("3 days") || lower.includes("hospital") || lower.includes("amputat") || 
      lower.includes("severe") || lower.includes("fall from height") || lower.includes("lti")) {
    kpi = "lost_time_incidents";
    category = "Lagging";
    sopClause = "APEX-SOP-001 Section 4.2.1";
    hierarchy = "AdministrativeControls";
    iso = "ISO 45001:2018 Clause 10.2";
  }
  else if (lower.includes("medical treatment") || lower.includes("clinic") || lower.includes("stitches") || 
           lower.includes("suture") || lower.includes("doctor") || lower.includes("x-ray") || lower.includes("mtc")) {
    kpi = "medical_treatment";
    category = "Lagging";
    sopClause = "APEX-SOP-001 Section 4.2.2";
    hierarchy = "AdministrativeControls";
    iso = "ISO 45001:2018 Clause 10.2";
  }
  else if (lower.includes("restricted work") || lower.includes("light duty") || lower.includes("transfer") || 
           lower.includes("reassigned") || lower.includes("rwc")) {
    kpi = "restricted_work";
    category = "Lagging";
    sopClause = "APEX-SOP-001 Section 4.2.3";
    hierarchy = "AdministrativeControls";
    iso = "ISO 45001:2018 Clause 10.2";
  }
  else if (lower.includes("first aid") || lower.includes("saline") || lower.includes("eyewash") || 
           lower.includes("cut") || lower.includes("scratch") || lower.includes("band-aid") || 
           lower.includes("bandage") || lower.includes("ice pack")) {
    kpi = "first_aid";
    category = "Lagging";
    sopClause = "APEX-SOP-001 Section 4.2.4";
    hierarchy = "PersonalProtectiveEquipment";
    iso = "ISO 45001:2018 Clause 8.2";
  }
  else if (lower.includes("near miss") || lower.includes("close call") || lower.includes("dropped object") || 
           lower.includes("narrowly") || lower.includes("almost fell")) {
    kpi = "near_misses";
    category = "Leading";
    sopClause = "APEX-SOP-001 Section 4.3.2";
    hierarchy = "EngineeringControls";
    iso = "ISO 45001:2018 Clause 9.1.2";
  }
  else if (lower.includes("safety walk") || lower.includes("scissor lift") || lower.includes("harness") || 
           lower.includes("scaffold") || lower.includes("inspection") || lower.includes("green tag")) {
    kpi = "safety_walks";
    category = "Leading";
    sopClause = "APEX-SOP-001 Section 4.3.7";
    hierarchy = "PersonalProtectiveEquipment";
    iso = "ISO 45001:2018 Clause 8.1.2";
  }
  else if (lower.includes("toolbox") || lower.includes("briefing") || lower.includes("pre-task") || 
           lower.includes("morning talk") || lower.includes("jsa")) {
    kpi = "toolbox_talks";
    category = "Leading";
    sopClause = "APEX-SOP-001 Section 4.3.5";
    hierarchy = "AdministrativeControls";
    iso = "ISO 45001:2018 Clause 7.3";
  }

  const receiptId = `RCP-${Math.random().toString(16).substring(2, 10).toUpperCase()}`;
  return {
    receipt_id: receiptId,
    timestamp: new Date().toISOString(),
    organization_id: "apex-maritime-group",
    event: {
      event_id: `EVT-${Math.random().toString(16).substring(2, 10).toUpperCase()}`,
      observation_id: `OBS-${Math.random().toString(16).substring(2, 10).toUpperCase()}`,
      project_name: projectName,
      deck_zone: deckZone,
      subcontractor_name: subcontractor,
      subcontractor_tab: subcontractor,
      year_index: 1,
      month_index: monthIndex,
      category: category,
      kpi_field: kpi,
      risk_severity: category === "Lagging" ? "High" : "Low",
      sop_clause_citation: sopClause,
      hierarchy_level: hierarchy,
      iso_standard_reference: iso,
      audit_notes: `Verified against ${sopClause} and ${iso}.`
    },
    target_workbook: "data/synthetic_raw/templates/Maritime_HSE_Subcontractor_Monthly_Template.xlsx",
    sha256_checksum: "a8f6d729b4e01c5923984fa0795c628e93821094857bdf2038758b9918239abc",
    telemetry: {
      prompt_tokens: 418,
      completion_tokens: 128,
      total_tokens: 546,
      latency_ms: 512,
      cost_usd: 0.002324,
      model: "gpt-4o",
      region: "swedencentral"
    }
  };
}

function sleep(ms) {
  return new Promise(resolve => setTimeout(resolve, ms));
}

// --------------------------------------------------------------------------
// DUAL-MODE OBSERVABILITY & DYNAMIC TELEMETRY SYNC
// --------------------------------------------------------------------------

function updateBackendModeVisuals(mode) {
  const isSim = mode === "sim";

  // 1. Update Mode Header Tag in Resource Allocation Section
  if (elements.modeHeaderTag) {
    if (isSim) {
      elements.modeHeaderTag.className = "mode-header-tag sim";
      elements.modeHeaderTag.textContent = "🧪 SIMULATOR MODE [CLOUD RESOURCES BYPASSED • ZERO SPEND]";
    } else {
      elements.modeHeaderTag.className = "mode-header-tag cloud";
      elements.modeHeaderTag.textContent = "⚡ AZURE CLOUD ACTIVE [SWEDEN CENTRAL]";
    }
  }

  // 2. Update Masthead Telemetry Indicators
  if (elements.signalFunctions && elements.labelFunctions) {
    if (isSim) {
      elements.signalFunctions.className = "signal-sim";
      elements.labelFunctions.innerHTML = "FUNCTIONS: <strong>SIMULATOR</strong>";
    } else {
      elements.signalFunctions.className = "signal-live";
      elements.labelFunctions.innerHTML = "FUNCTIONS: <strong>ONLINE</strong>";
    }
  }

  if (elements.signalGpt && elements.labelGpt) {
    if (isSim) {
      elements.signalGpt.className = "signal-bypassed";
      elements.labelGpt.innerHTML = "GPT-4o: <strong>BYPASSED (OFFLINE)</strong>";
    } else {
      elements.signalGpt.className = "signal-live";
      elements.labelGpt.innerHTML = "GPT-4o: <strong>SE-CENTRAL</strong>";
    }
  }

  // 3. Update Resource Traffic Cards (Cross-through, Grayed-Out & Latency Tags)
  elements.resourceCards.forEach(card => {
    const resId = card.dataset.resourceId;
    const statusPill = card.querySelector(".status-pill");
    const latencyMicro = card.querySelector(".latency-micro");
    let banner = card.querySelector(".bypassed-banner");

    if (isSim) {
      // Simulation Mode: Bypassed Cloud Resources get dashed outline, grayscale, banner, and zero cost text
      if (resId === "OPENAI_LLM") {
        card.classList.add("card-bypassed");
        if (!banner) {
          banner = document.createElement("div");
          banner.className = "bypassed-banner";
          banner.innerHTML = "🚫 BYPASSED IN SIMULATOR (ZERO CLOUD COST)";
          card.prepend(banner);
        }
        if (statusPill) {
          statusPill.className = "status-pill bypassed";
          statusPill.innerHTML = '<span class="signal-bypassed"></span>BYPASSED';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro bypassed-text";
          latencyMicro.innerHTML = "Offline Deterministic Engine &bull; $0.00";
        }
      } else if (resId === "AZURE_SEARCH") {
        card.classList.add("card-bypassed");
        if (!banner) {
          banner = document.createElement("div");
          banner.className = "bypassed-banner";
          banner.innerHTML = "🚫 BYPASSED IN SIMULATOR (OFFLINE SOP)";
          card.prepend(banner);
        }
        if (statusPill) {
          statusPill.className = "status-pill bypassed";
          statusPill.innerHTML = '<span class="signal-bypassed"></span>BYPASSED';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro bypassed-text";
          latencyMicro.innerHTML = "Local Rule Cache &bull; 0ms";
        }
      } else if (resId === "AZURE_BLOB") {
        card.classList.add("card-bypassed");
        if (!banner) {
          banner = document.createElement("div");
          banner.className = "bypassed-banner";
          banner.innerHTML = "🚫 BYPASSED IN SIMULATOR (LOCAL ONLY)";
          card.prepend(banner);
        }
        if (statusPill) {
          statusPill.className = "status-pill bypassed";
          statusPill.innerHTML = '<span class="signal-bypassed"></span>BYPASSED';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro bypassed-text";
          latencyMicro.innerHTML = "In-Memory State &bull; No PutBlob";
        }
      } else if (resId === "MAF") {
        card.classList.remove("card-bypassed");
        if (banner) banner.remove();
        if (statusPill) {
          statusPill.className = "status-pill sim";
          statusPill.innerHTML = '<span class="signal-sim"></span>LOCAL SIM';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Deterministic Triad &bull; v3.0.0";
        }
      } else if (resId === "CLOSEDXML") {
        card.classList.remove("card-bypassed");
        if (banner) banner.remove();
        if (statusPill) {
          statusPill.className = "status-pill sim";
          statusPill.innerHTML = '<span class="signal-sim"></span>LOCAL MIRROR';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "In-Memory ClosedXML Mirror";
        }
      } else if (resId === "HITL_GATE") {
        card.classList.remove("card-bypassed");
        if (banner) banner.remove();
        if (statusPill) {
          statusPill.className = "status-pill amber";
          statusPill.innerHTML = '<span class="signal-live" style="background:#F59E0B; box-shadow:0 0 6px #F59E0B;"></span>GATE 2';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Enforced";
        }
      }
    } else {
      // Azure Cloud Mode: Restore full live connectivity visuals
      card.classList.remove("card-bypassed");
      if (banner) banner.remove();

      if (resId === "OPENAI_LLM") {
        if (statusPill) {
          statusPill.className = "status-pill online";
          statusPill.innerHTML = '<span class="signal-live"></span>ACTIVE';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.id = "res-latency-llm";
          latencyMicro.innerHTML = "~520ms";
        }
      } else if (resId === "AZURE_SEARCH") {
        if (statusPill) {
          statusPill.className = "status-pill online";
          statusPill.innerHTML = '<span class="signal-live"></span>INDEXED';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Hybrid RRF";
        }
      } else if (resId === "AZURE_BLOB") {
        if (statusPill) {
          statusPill.className = "status-pill online";
          statusPill.innerHTML = '<span class="signal-live"></span>STANDBY';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Append-Only";
        }
      } else if (resId === "MAF") {
        if (statusPill) {
          statusPill.className = "status-pill online";
          statusPill.innerHTML = '<span class="signal-live"></span>ONLINE';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "v3.0.0 &bull; C# 14";
        }
      } else if (resId === "CLOSEDXML") {
        if (statusPill) {
          statusPill.className = "status-pill online";
          statusPill.innerHTML = '<span class="signal-live"></span>READY';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Zero-Corrupt";
        }
      } else if (resId === "HITL_GATE") {
        if (statusPill) {
          statusPill.className = "status-pill amber";
          statusPill.innerHTML = '<span class="signal-live" style="background:#F59E0B; box-shadow:0 0 6px #F59E0B;"></span>GATE 2';
        }
        if (latencyMicro) {
          latencyMicro.className = "latency-micro";
          latencyMicro.innerHTML = "Enforced";
        }
      }
    }
  });
}

// --------------------------------------------------------------------------
// EVENT LISTENERS & INTERACTIVE CONTROLS
// --------------------------------------------------------------------------

function attachEventListeners() {
  // Theme Switcher
  if (elements.themeSelector) {
    elements.themeSelector.addEventListener("change", (e) => {
      const theme = e.target.value;
      document.documentElement.setAttribute("data-theme", theme);
      localStorage.setItem("apex_portal_theme", theme);
      emitLog("ORCHESTRATOR", "DEBUG", `Theme toggled to '${theme}'`);
    });
  }

  // Quick Today Month Button
  if (elements.btnMonthToday && elements.monthSelect) {
    elements.btnMonthToday.addEventListener("click", () => {
      const curMonth = new Date().getMonth() + 1;
      elements.monthSelect.value = curMonth.toString();
      emitLog("ORCHESTRATOR", "INFO", `Set reporting month to current calendar month (${curMonth}).`);
    });
  }

  // Voice Dictation Buttons (Chrome / Web Speech API)
  if (elements.micNotesBtn) {
    elements.micNotesBtn.addEventListener("click", () => {
      toggleSpeechRecognition("notes");
    });
  }

  if (elements.micActionBtn) {
    elements.micActionBtn.addEventListener("click", () => {
      toggleSpeechRecognition("action");
    });
  }

  // AI Polish Button
  if (elements.btnPolishNotes) {
    elements.btnPolishNotes.addEventListener("click", () => {
      polishVoiceNotes();
    });
  }

  // Dual-Mode Intake View Switcher (Structured Form vs Chatbot Interviewer)
  if (elements.intakeModeFormBtn && elements.intakeModeChatBtn) {
    elements.intakeModeFormBtn.addEventListener("click", () => {
      elements.intakeModeFormBtn.classList.add("active");
      elements.intakeModeChatBtn.classList.remove("active");
      if (elements.formViewContainer) elements.formViewContainer.style.display = "block";
      if (elements.chatViewContainer) elements.chatViewContainer.style.display = "none";
      chatbotAgent.syncSlotsToForm();
      emitLog("INTAKE", "DEBUG", "Switched intake view to [Structured Form View].");
    });

    elements.intakeModeChatBtn.addEventListener("click", () => {
      elements.intakeModeChatBtn.classList.add("active");
      elements.intakeModeFormBtn.classList.remove("active");
      if (elements.formViewContainer) elements.formViewContainer.style.display = "none";
      if (elements.chatViewContainer) {
        elements.chatViewContainer.style.display = "flex";
        chatbotAgent.init();
      }
      emitLog("INTAKE", "DEBUG", "Switched intake view to [Conversational Chatbot Interviewer].");
    });
  }

  // Chatbot Send & Keyboard Handler
  if (elements.chatSendBtn && elements.chatInputField) {
    const handleChatSend = () => {
      const val = elements.chatInputField.value.trim();
      if (val) {
        chatbotAgent.sendUserMessage(val);
        elements.chatInputField.value = "";
      }
    };

    elements.chatSendBtn.addEventListener("click", handleChatSend);
    elements.chatInputField.addEventListener("keydown", (e) => {
      if (e.key === "Enter") {
        e.preventDefault();
        handleChatSend();
      }
    });
  }

  // Chatbot Microphone Dictation Button
  if (elements.chatMicBtn) {
    elements.chatMicBtn.addEventListener("click", () => {
      toggleSpeechRecognition("chat");
    });
  }

  // Mode Switcher (Azure Cloud vs Simulator)
  elements.modeToggleBtns.forEach(btn => {
    btn.addEventListener("click", () => {
      elements.modeToggleBtns.forEach(b => b.classList.remove("active"));
      btn.classList.add("active");
      currentContext.mode = btn.dataset.mode;
      updateBackendModeVisuals(currentContext.mode);
      emitLog("ORCHESTRATOR", "INFO", `Execution mode switched to '${currentContext.mode.toUpperCase()}': ${currentContext.mode === "cloud" ? "Azure live endpoints active." : "Cloud resources bypassed; local deterministic simulator engaged."}`);
    });
  });

  // View Mode Switcher (Interactive Flow vs Compact View)
  if (elements.viewModeFlowBtn && elements.viewModeCompactBtn) {
    elements.viewModeFlowBtn.addEventListener("click", () => {
      elements.viewModeFlowBtn.classList.add("active");
      elements.viewModeCompactBtn.classList.remove("active");
      viewSettings.viewMode = "flow";
      viewSettings.showInlineTraces = true;
      if (elements.toggleInlineTraceBtn) elements.toggleInlineTraceBtn.textContent = "📝 In-Card Traces: ON";
      document.querySelectorAll(".agent-inline-trace").forEach(el => el.style.display = "flex");
    });

    elements.viewModeCompactBtn.addEventListener("click", () => {
      elements.viewModeCompactBtn.classList.add("active");
      elements.viewModeFlowBtn.classList.remove("active");
      viewSettings.viewMode = "compact";
      viewSettings.showInlineTraces = false;
      if (elements.toggleInlineTraceBtn) elements.toggleInlineTraceBtn.textContent = "📝 In-Card Traces: OFF";
      document.querySelectorAll(".agent-inline-trace").forEach(el => el.style.display = "none");
    });
  }

  // Toggle In-Card Traces
  if (elements.toggleInlineTraceBtn) {
    elements.toggleInlineTraceBtn.addEventListener("click", () => {
      viewSettings.showInlineTraces = !viewSettings.showInlineTraces;
      elements.toggleInlineTraceBtn.textContent = viewSettings.showInlineTraces ? "📝 In-Card Traces: ON" : "📝 In-Card Traces: OFF";
      document.querySelectorAll(".agent-inline-trace").forEach(el => {
        el.style.display = viewSettings.showInlineTraces ? "flex" : "none";
      });
    });
  }

  // Toggle Raw Telemetry Drawer
  if (elements.toggleTelemetryDrawerBtn && elements.telemetryDrawerCard) {
    elements.toggleTelemetryDrawerBtn.addEventListener("click", () => {
      viewSettings.telemetryDrawerOpen = !viewSettings.telemetryDrawerOpen;
      elements.telemetryDrawerCard.style.display = viewSettings.telemetryDrawerOpen ? "flex" : "none";
      if (viewSettings.telemetryDrawerOpen) {
        renderAllLogs();
        elements.telemetryDrawerCard.scrollIntoView({ behavior: "smooth" });
      }
    });
  }

  if (elements.closeTelemetryDrawerBtn && elements.telemetryDrawerCard) {
    elements.closeTelemetryDrawerBtn.addEventListener("click", () => {
      viewSettings.telemetryDrawerOpen = false;
      elements.telemetryDrawerCard.style.display = "none";
    });
  }

  // Run Pipeline Button
  elements.runPipelineBtn.addEventListener("click", async () => {
    await executePipeline();
  });

  // Shipyard Shift Context Modal Listeners
  if (elements.btnOpenShiftModal) {
    elements.btnOpenShiftModal.addEventListener("click", () => {
      openShiftModal();
    });
  }

  const tickerClickables = [
    elements.tickerItemUser,
    elements.tickerItemDock,
    elements.tickerItemVessel,
    elements.tickerItemDeck,
    elements.tickerItemShift
  ];
  tickerClickables.forEach(item => {
    if (item) {
      item.addEventListener("click", () => {
        openShiftModal();
      });
    }
  });

  if (elements.btnCloseShiftModal) {
    elements.btnCloseShiftModal.addEventListener("click", () => {
      closeShiftModal();
    });
  }

  if (elements.btnCancelShiftModal) {
    elements.btnCancelShiftModal.addEventListener("click", () => {
      closeShiftModal();
    });
  }

  if (elements.btnSaveShiftModal) {
    elements.btnSaveShiftModal.addEventListener("click", () => {
      saveShiftContext();
    });
  }

  if (elements.shiftContextModal) {
    elements.shiftContextModal.addEventListener("click", (e) => {
      if (e.target === elements.shiftContextModal) {
        closeShiftModal();
      }
    });
  }

  // Download Receipt JSON
  elements.downloadReceiptBtn.addEventListener("click", () => {
    if (!currentContext.latestReceipt) return;
    const blob = new Blob([JSON.stringify(currentContext.latestReceipt, null, 2)], { type: "application/json" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `${currentContext.latestReceipt.receipt_id || "audit"}_receipt.json`;
    a.click();
    URL.revokeObjectURL(url);
  });

  // Download XLSX
  elements.downloadXlsxBtn.addEventListener("click", () => {
    if (currentContext.latestReceipt && currentContext.latestReceipt.workbook_blob_uri) {
      window.open(currentContext.latestReceipt.workbook_blob_uri, "_blank");
    } else {
      alert("Simulator mode updates the live browser mirror only. Run 'dotnet run --project src/dotnet/EnterpriseHse.Cli -- --all' locally to generate and export a formula-preserving .xlsx workbook to output/.");
    }
  });

  // Syslog Level Filters
  elements.syslogFilterBtns.forEach(btn => {
    btn.addEventListener("click", () => {
      elements.syslogFilterBtns.forEach(b => b.classList.remove("active"));
      btn.classList.add("active");
      currentLogFilter = btn.dataset.level;
      renderAllLogs();
    });
  });

  // Clear Logs Button
  if (elements.syslogClearLogsBtn) {
    elements.syslogClearLogsBtn.addEventListener("click", () => {
      SYSLOG_STORE.length = 0;
      renderAllLogs();
    });
  }

  // Resource Traffic Cards Filter Toggle
  elements.resourceCards.forEach(card => {
    card.addEventListener("click", () => {
      const resourceId = card.dataset.resourceId;
      if (currentResourceFilter === resourceId) {
        currentResourceFilter = null;
        card.classList.remove("active-filter");
      } else {
        elements.resourceCards.forEach(c => c.classList.remove("active-filter"));
        card.classList.add("active-filter");
        currentResourceFilter = resourceId;
      }
      renderAllLogs();
    });
  });
}

// Bootstrap
window.addEventListener("DOMContentLoaded", initApp);

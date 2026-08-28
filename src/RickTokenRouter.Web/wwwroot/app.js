const state = {
  language: localStorage.getItem("ricktoken-language") || "zh-CN",
  languageDirty: false,
  dashboard: null,
  activePlatform: null,
  selectedGroupId: null,
  sortField: "weightedScore",
  sortDescending: true,
  clearPassword: false,
  clearToken: false,
  draftKeyIds: new Set(),
  draftBlacklistIds: new Set(),
  // 平台 → 该平台阈值的草稿。存原始字符串而不是数字：用户还没输完的
  // 半截内容（"0." 之类）也要原样留住，等到保存时才校验。
  draftPlatforms: {},
  settingsHydrated: false,
  requestInFlight: false
};

const texts = {
  "zh-CN": {
    password: "访问口令", showHide: "显示或隐藏口令", login: "登录", theme: "主题", system: "跟随系统", light: "浅色", dark: "深色", language: "语言",
    connection: "连接与认证", site: "站点", openSite: "访问站点", email: "邮箱", token: "Token", secretKeep: "保持不变", clearPassword: "清除已保存的密码", clearToken: "清除已保存的 Token",
    polling: "轮询间隔", seconds: "秒", secureAuth: "安全保存认证", strategy: "路由策略", platform: "平台", economy: "省钱", balanced: "均衡", speed: "极速",
    stickiness: "分组粘性", priceRange: "价格范围", to: "至", confidenceAdvanced: "置信度高级设置", impact: "影响强度", minConfidence: "最低置信度", range02: "范围 0-2", range01: "范围 0-1",
    blacklist: "黑名单分组", disable: "禁用", id: "ID", name: "名称", status: "状态", refreshGroups: "刷新后显示分组", save: "保存", refresh: "刷新", simulate: "模拟", routeNow: "立即路由", manual: "手动选择", auto: "自动路由",
    planStatus: "方案状态", group: "分组", plan: "方案", multiplier: "倍率", firstToken: "首字", confidenceSamples: "置信度 / 样本", weightedScore: "加权得分", lastSample: "最后样本", refreshPlans: "刷新后显示方案", route: "路由", key: "Key", groupName: "分组名称", refreshKeys: "刷新后显示 Key", ready: "就绪", processing: "正在处理",
    invalidRange: "价格范围必须是非负有限数值，且最小值不能大于最大值。", invalidStickiness: "分组粘性必须是非负有限数值。", invalidImpact: "置信度影响强度", invalidMinimumConfidence: "最低置信度", configuredPassword: "密码已配置", configuredToken: "Token 已配置", noAuth: "未配置认证",
    loginExpired: "登录已失效。", requestFailed: "请求失败。", select: "选择", logout: "退出登录", target: "目标分组", noCandidate: "无可用候选", updated: "更新于", recommended: "推荐", available: "可用", warning: "警告", error: "异常", disabled: "停用", blacklisted: "黑名单", unbound: "未绑定"
  },
  "en-US": {
    password: "Access password", showHide: "Show or hide password", login: "Log in", theme: "Theme", system: "System", light: "Light", dark: "Dark", language: "Language",
    connection: "Connection and authentication", site: "Site", openSite: "Open site", email: "Email", token: "Token", secretKeep: "Leave unchanged", clearPassword: "Clear saved password", clearToken: "Clear saved Token",
    polling: "Polling interval", seconds: "sec", secureAuth: "Securely save authentication", strategy: "Routing strategy", platform: "Platform", economy: "Economy", balanced: "Balanced", speed: "Speed",
    stickiness: "Group stickiness", priceRange: "Price range", to: "to", confidenceAdvanced: "Advanced confidence settings", impact: "Impact", minConfidence: "Minimum confidence", range02: "Range: 0-2", range01: "Range: 0-1",
    blacklist: "Blacklisted groups", disable: "Disable", id: "ID", name: "Name", status: "Status", refreshGroups: "Groups appear after refresh", save: "Save", refresh: "Refresh", simulate: "Simulate", routeNow: "Route now", manual: "Manual selection", auto: "Automatic routing",
    planStatus: "Plan status", group: "Group", plan: "Plan", multiplier: "Multiplier", firstToken: "First token", confidenceSamples: "Confidence / samples", weightedScore: "Weighted score", lastSample: "Last sample", refreshPlans: "Plans appear after refresh", route: "Route", key: "Key", groupName: "Group name", refreshKeys: "Keys appear after refresh", ready: "Ready", processing: "Processing",
    invalidRange: "Price range must be finite and non-negative, and the minimum cannot exceed the maximum.", invalidStickiness: "Group stickiness must be a finite non-negative number.", invalidImpact: "Confidence impact", invalidMinimumConfidence: "Minimum confidence", configuredPassword: "Password configured", configuredToken: "Token configured", noAuth: "No authentication configured",
    loginExpired: "Your session has expired.", requestFailed: "Request failed.", select: "Select", logout: "Log out", target: "Target group", noCandidate: "no available candidate", updated: "Updated", recommended: "Recommended", available: "Available", warning: "Warning", error: "Error", disabled: "Disabled", blacklisted: "Blacklisted", unbound: "Unbound"
  }
};

function t(key) { return texts[state.language]?.[key] ?? texts["zh-CN"][key] ?? key; }

function translateServerText(value) {
  if (state.language === "zh-CN" || !value) return value || "";
  const exact = { "就绪": "Ready", "配置已保存。": "Settings saved.", "网络连接失败。": "Network connection failed.", "请求超时。": "Request timed out.", "操作失败。": "Operation failed.", "没有可用候选": "No available candidates", "已选择初始路由": "Initial route selected", "当前路由不可用": "Current route is unavailable", "当前路由已是最优": "Current route is already optimal", "推荐": "Recommended", "可用": "Available", "警告": "Warning", "异常": "Error", "停用": "Disabled", "黑名单": "Blacklisted", "手动": "Manual", "未绑定": "Unbound" };
  if (exact[value]) return exact[value];
  if (value.startsWith("目标分组：无可用候选")) return `${t("target")}: ${t("noCandidate")}`;
  if (value.startsWith("目标分组：")) return `${t("target")}:${value.slice(5)}`;
  if (value.startsWith("更新于 ")) return `${t("updated")} ${value.slice(4)}`;
  if (value.startsWith("站点地址无效")) return "The site URL is invalid; only HTTP and HTTPS are supported.";
  if (value.startsWith("价格范围必须是")) return t("invalidRange");
  if (value.startsWith("分组粘性必须是")) return t("invalidStickiness");
  if (value.startsWith("置信度影响强度必须在")) return "Confidence impact must be between 0 and 2.";
  if (value.startsWith("最低置信度必须在")) return "Minimum confidence must be between 0 and 1.";
  if (value.startsWith("访问口令错误")) return "Incorrect access password.";
  if (value.startsWith("请求来源校验失败")) return "Request origin validation failed.";
  if (value.startsWith("该平台没有可路由的 Key")) return "This platform has no routable keys; showing candidates only.";
  if (value.startsWith("模拟完成；两个平台共 ")) return value.replace("模拟完成；两个平台共 ", "Simulation complete; ").replace(" 个 Key 可切换。", " keys can be switched.");
  if (value.startsWith("路由完成；切换 ")) return value.replace("路由完成；切换 ", "Routing complete; switched ").replace(" 个，失败 ", ", failed ").replace(" 个。", ".");
  return value
    .replaceAll("配置已保存。", "Settings saved.")
    .replaceAll("手动路由完成", "Manual routing completed")
    .replaceAll("自动路由已关闭", "automatic routing disabled")
    .replaceAll("自动路由已启动", "Automatic routing started")
    .replaceAll("自动路由已停止", "Automatic routing stopped");
}

function applyLanguage() {
  document.documentElement.lang = state.language;
  const set = (selector, key) => { const element = $(selector); if (element) element.textContent = t(key); };
  const setButton = (selector, key) => { const element = $(selector); if (element) { const icon = element.querySelector("span[aria-hidden='true']"); element.textContent = ""; if (icon) element.append(icon); element.append(document.createTextNode(t(key))); } };
  const attr = (selector, name, key) => { const element = $(selector); if (element) element.setAttribute(name, t(key)); };
  set("#webPasswordLabel", "password"); set("#loginButton", "login"); set("#themeLabel", "theme"); set("#siteLabel", "site"); set("#emailLabel", "email"); set("#passwordLabel", "password");
  set("#pollingLabel", "polling"); set("#secondsLabel", "seconds"); set("#secureAuthLabel", "secureAuth"); set("#languageLabel", "language"); set("#tokenLabel", "token");
  set("#connectionTitle", "connection"); set("#strategyTitle", "strategy"); set("#blacklistTitle", "blacklist"); set("#providerTitle", "planStatus");
  setButton("#saveButton", "save"); setButton("#refreshButton", "refresh"); setButton("#dryRunButton", "simulate"); setButton("#routeButton", "routeNow"); setButton("#manualButton", "manual");
  set("#autoRouting + .switch + span", "auto");
  set("#stickinessLabel", "stickiness"); set("#priceRangeLabel", "priceRange"); set("#priceToLabel", "to"); set("#confidenceAdvancedLabel", "confidenceAdvanced"); set("#impactLabel", "impact"); set("#minConfidenceLabel", "minConfidence");
  set("#groupDisableHeader", "disable"); set("#groupNameHeader", "name"); set("#groupPlatformHeader", "platform"); set("#groupStatusHeader", "status"); set("#providerGroupHeader", "group"); set("#providerPlanHeader", "plan"); set("#providerStatusHeader", "status"); set("#providerLastSampleHeader", "lastSample"); set("#keyRouteHeader", "route"); set("#keyStatusHeader", "status"); set("#keyGroupHeader", "group"); set("#keyGroupNameHeader", "groupName");
  const sortHeaders = [["[data-sort=multiplier]", "multiplier"], ["[data-sort=latency]", "firstToken"], ["[data-sort=confidence]", "confidenceSamples"], ["[data-sort=weightedScore]", "weightedScore"]];
  sortHeaders.forEach(([selector, key]) => { const element = $(selector); if (element) { const icon = element.querySelector("span"); element.textContent = t(key) + " "; if (icon) element.append(icon); } });
  attr("#toggleLoginPassword", "title", "showHide"); attr("#toggleLoginPassword", "aria-label", "showHide"); attr("#logoutButton", "title", "logout"); attr("#logoutButton", "aria-label", "logout");
  attr("#visitSite", "title", "openSite"); attr("#visitSite", "aria-label", "openSite"); attr("#clearPassword", "title", "clearPassword"); attr("#clearPassword", "aria-label", "clearPassword"); attr("#clearToken", "title", "clearToken"); attr("#clearToken", "aria-label", "clearToken");
  const theme = { system: "system", light: "light", dark: "dark" }; Object.entries(theme).forEach(([value, key]) => { const option = $(`#themeSelect option[value="${value}"]`); if (option) option.textContent = t(key); });
  const staticTexts = [["#languageSelect option[value=zh-CN]", "chinese"], ["#languageSelect option[value=en-US]", "english"], [".segmented label:nth-child(1) span", "economy"], [".segmented label:nth-child(2) span", "balanced"], [".segmented label:nth-child(3) span", "speed"]];
  staticTexts.forEach(([selector, key]) => { const element = $(selector); if (element) element.textContent = key === "chinese" ? "中文" : key === "english" ? "English" : t(key); });
  attr("#languageSelect", "aria-label", "language"); attr("#themeSelect", "aria-label", "theme"); attr("#platformTabs", "aria-label", "platform"); attr(".command-bar", "aria-label", "route"); attr("#minimumPriceMultiplier", "aria-label", "priceRange"); attr("#maximumPriceMultiplier", "aria-label", "priceRange"); attr("#confidenceImpact", "title", "range02"); attr("#minimumConfidence", "title", "range01"); attr("#busyIndicator", "aria-label", "processing");
  $("#password").placeholder = t("secretKeep"); $("#bearerToken").placeholder = t("secretKeep");
}

const $ = (selector) => document.querySelector(selector);
const $$ = (selector) => [...document.querySelectorAll(selector)];

async function api(path, options = {}) {
  const response = await fetch(path, {
    credentials: "same-origin",
    ...options,
    headers: {
      "X-RickToken-Web": "1",
      ...(options.body ? { "Content-Type": "application/json" } : {}),
      ...(options.headers || {})
    }
  });

  if (response.status === 401 && path !== "/api/auth/login") {
    showLogin();
    throw new Error(t("loginExpired"));
  }

  const body = await response.json().catch(() => ({}));
  if (!response.ok) {
    throw new Error(translateServerText(body.error) || t("requestFailed"));
  }
  return body;
}

function showLogin() {
  $("#appShell").hidden = true;
  $("#loginView").hidden = false;
  window.setTimeout(() => $("#webPassword").focus(), 0);
}

function showApp() {
  $("#loginView").hidden = true;
  $("#appShell").hidden = false;
}

function applyTheme(theme) {
  document.documentElement.removeAttribute("data-theme");
  if (theme === "light" || theme === "dark") {
    document.documentElement.dataset.theme = theme;
  }
}

function escapeHtml(value) {
  return String(value ?? "")
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#039;");
}

function enumValue(value) {
  return String(value || "").replace(/^./, char => char.toLowerCase());
}

function formatNumber(value, digits = 4) {
  return Number.isFinite(value) ? value.toFixed(digits).replace(/\.?0+$/, "") : "-";
}

function formatPercent(value) {
  return Number.isFinite(value) ? `${(value * 100).toFixed(1)}%` : "-";
}

function formatScore(value) {
  if (!Number.isFinite(value)) return "-";
  return `${value > 0 ? "+" : ""}${value.toFixed(4)}`;
}

function parseMultiplier(raw) {
  const text = String(raw ?? "").trim().replace(",", ".");
  const value = text === "" ? Number.NaN : Number(text);
  return Number.isFinite(value) && value >= 0 ? value : Number.NaN;
}

function readBounded(raw, minimum, maximum, label, scope) {
  const value = Number.parseFloat(raw);
  if (!Number.isFinite(value) || value < minimum || value > maximum) {
    throw new Error(`${scope}: ${label} must be between ${minimum} and ${maximum}.`);
  }
  return value;
}

function formatDate(value) {
  if (!value) return "-";
  const date = new Date(value);
  return Number.isNaN(date.valueOf()) ? "-" : new Intl.DateTimeFormat(state.language, {
    month: "2-digit", day: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit",
    hour12: false
  }).format(date);
}

function activeView(dashboard) {
  return dashboard.platforms.find(view => view.platform === state.activePlatform)
    ?? dashboard.platforms[0]
    ?? null;
}

function displayNameOf(platform) {
  return state.dashboard?.platforms.find(view => view.platform === platform)?.displayName ?? platform;
}

/// 把输入框里的内容存回当前平台的草稿。切标签和保存之前都必须先调，否则编辑会丢。
function capturePlatformDraft() {
  const draft = state.draftPlatforms[state.activePlatform];
  if (!draft) return;
  draft.routingMode = $('input[name="routingMode"]:checked')?.value || draft.routingMode;
  draft.groupStickiness = $("#groupStickiness").value;
  draft.minimumPriceMultiplier = $("#minimumPriceMultiplier").value;
  draft.maximumPriceMultiplier = $("#maximumPriceMultiplier").value;
  draft.confidenceImpact = $("#confidenceImpact").value;
  draft.minimumConfidence = $("#minimumConfidence").value;
}

function applyPlatformDraft() {
  const draft = state.draftPlatforms[state.activePlatform];
  if (!draft) return;
  $("#groupStickiness").value = draft.groupStickiness;
  $("#minimumPriceMultiplier").value = draft.minimumPriceMultiplier;
  $("#maximumPriceMultiplier").value = draft.maximumPriceMultiplier;
  $("#confidenceImpact").value = draft.confidenceImpact;
  $("#minimumConfidence").value = draft.minimumConfidence;
  const modeInput = $(`input[name="routingMode"][value="${draft.routingMode}"]`);
  if (modeInput) modeInput.checked = true;
}

function hydrateSettings(dashboard, force = false) {
  if (state.settingsHydrated && !force) return;
  const settings = dashboard.settings;
  if (!state.languageDirty) {
    state.language = settings.language === "english" ? "en-US" : "zh-CN";
  }
  $("#languageSelect").value = state.language;
  localStorage.setItem("ricktoken-language", state.language);
  $("#baseUrl").value = settings.baseUrl;
  $("#visitSite").href = settings.baseUrl;
  $("#email").value = settings.email;
  $("#password").value = "";
  $("#bearerToken").value = "";
  $("#pollingInterval").value = settings.pollingIntervalSeconds;
  $("#persistCredentials").checked = settings.persistCredentials;
  $("#themeSelect").value = enumValue(settings.themeMode);

  state.draftPlatforms = {};
  for (const view of dashboard.platforms) {
    state.draftPlatforms[view.platform] = {
      routingMode: enumValue(view.settings.routingMode),
      groupStickiness: String(view.settings.groupStickiness),
      minimumPriceMultiplier: String(view.settings.minimumPriceMultiplier),
      maximumPriceMultiplier: String(view.settings.maximumPriceMultiplier),
      confidenceImpact: String(view.settings.confidenceImpact),
      minimumConfidence: String(view.settings.minimumConfidence)
    };
  }
  applyPlatformDraft();

  state.clearPassword = false;
  state.clearToken = false;
  state.draftKeyIds = new Set(settings.selectedKeyIds);
  state.draftBlacklistIds = new Set(settings.blacklistedGroupIds);
  state.settingsHydrated = true;
  applyTheme($("#themeSelect").value);
  applyLanguage();
  updateCredentialState(settings);
  updateSecretControls(settings);
}

function updateCredentialState(settings) {
  const parts = [];
  if (settings.hasPassword && !state.clearPassword) parts.push(t("configuredPassword"));
  if (settings.hasBearerToken && !state.clearToken) parts.push(t("configuredToken"));
  $("#credentialState").textContent = parts.length ? parts.join(" · ") : t("noAuth");
  $("#persistCredentials").disabled = !settings.canPersistCredentials;
  $("#persistCredentials").title = settings.canPersistCredentials ? "" : settings.credentialProtection;
}

function updateSecretControls(settings) {
  $("#clearPassword").disabled = !settings.hasPassword && !$("#password").value;
  $("#clearToken").disabled = !settings.hasBearerToken && !$("#bearerToken").value;
  $("#password").closest(".secret-field").classList.toggle("secret-cleared", state.clearPassword);
  $("#bearerToken").closest(".secret-field").classList.toggle("secret-cleared", state.clearToken);
}

function renderPlatformTabs(platforms) {
  $("#platformTabs").innerHTML = platforms.map(view => {
    const active = view.platform === state.activePlatform;
    return `
    <button class="platform-tab ${active ? "active" : ""}" type="button" role="tab"
            data-platform="${escapeHtml(view.platform)}" aria-selected="${active}">
      <span class="platform-tab-name">${escapeHtml(view.displayName)}</span>
      <span class="platform-tab-meta">${state.language === "en-US" ? `${view.providers.length} plans · ${view.keys.length} keys` : `${view.providers.length} 方案 · ${view.keys.length} Key`}</span>
      <span class="status-dot ${escapeHtml(view.statusKind)}" aria-hidden="true"></span>
    </button>`;
  }).join("");
}

function renderGroups(groups) {
  $("#groupCount").textContent = state.language === "en-US" ? `${groups.length} ${groups.length === 1 ? "group" : "groups"}` : `${groups.length} 个分组`;
  $("#groupRows").innerHTML = groups.length ? groups.map(group => `
    <tr>
      <td><input type="checkbox" class="blacklist-check" data-id="${group.id}" aria-label="${t("disable")} ${escapeHtml(group.name)}" ${state.draftBlacklistIds.has(group.id) ? "checked" : ""}></td>
      <td>${group.id}</td>
      <td>${escapeHtml(group.name)}</td>
      <td>${escapeHtml(group.platform)}</td>
      <td><span class="state-badge ${group.status === "active" ? "available" : "error"}">${escapeHtml(group.status === "active" ? t("available") : t("error"))}</span></td>
    </tr>`).join("") : `<tr><td class="empty-state" colspan="5">${t("refreshGroups")}</td></tr>`;
}

function sortedProviders(providers) {
  const direction = state.sortDescending ? -1 : 1;
  return [...providers].sort((a, b) => {
    const left = a[state.sortField];
    const right = b[state.sortField];
    if (!Number.isFinite(left) && !Number.isFinite(right)) return (a.groupId ?? 0) - (b.groupId ?? 0);
    if (!Number.isFinite(left)) return 1;
    if (!Number.isFinite(right)) return -1;
    return (left - right) * direction || (a.groupId ?? 0) - (b.groupId ?? 0);
  });
}

function stateClass(value) {
  return ({ "推荐": "recommended", "可用": "available", "警告": "warning", "异常": "error", "停用": "error", "黑名单": "blacklisted", "Recommended": "recommended", "Available": "available", "Warning": "warning", "Error": "error", "Disabled": "error", "Blacklisted": "blacklisted" })[value] || "";
}

function renderProviders(providers) {
  const rows = sortedProviders(providers);
  if (state.selectedGroupId && !rows.some(row => row.groupId === state.selectedGroupId && row.canManualRoute)) {
    state.selectedGroupId = null;
  }
  $("#providerCount").textContent = state.language === "en-US" ? `${providers.length} ${providers.length === 1 ? "plan" : "plans"}` : `${providers.length} 个方案`;
  $("#providerRows").innerHTML = rows.length ? rows.map(provider => `
    <tr class="provider-row ${state.selectedGroupId === provider.groupId ? "selected" : ""}" data-group-id="${provider.groupId ?? ""}">
      <td><input type="radio" name="providerSelection" value="${provider.groupId ?? ""}" aria-label="${t("select")} ${escapeHtml(provider.plan)}" ${state.selectedGroupId === provider.groupId ? "checked" : ""} ${provider.canManualRoute ? "" : "disabled"}></td>
      <td>${provider.groupId ?? "-"}</td>
      <td title="${escapeHtml(provider.plan)}">${escapeHtml(provider.plan || "-")}</td>
      <td>${Number.isFinite(provider.multiplier) ? `${formatNumber(provider.multiplier)}x` : "-"}</td>
      <td>${Number.isFinite(provider.latency) ? `${provider.latency.toFixed(0)} ms` : "-"}</td>
      <td>${Number.isFinite(provider.confidence) ? `${formatPercent(provider.confidence)} / ${provider.sampleCount}` : "-"}</td>
      <td>${formatScore(provider.weightedScore)}</td>
      <td><span class="state-badge ${stateClass(provider.state)}">${escapeHtml(translateServerText(provider.state))}</span></td>
      <td>${formatDate(provider.checkedAt)}</td>
    </tr>`).join("") : `<tr><td class="empty-state" colspan="9">${t("refreshPlans")}</td></tr>`;
  $("#manualButton").disabled = state.dashboard?.isBusy || !state.selectedGroupId;
  updateSortIndicators();
}

function renderKeys(keys) {
  $("#keyCount").textContent = state.language === "en-US" ? `${keys.length} ${keys.length === 1 ? "key" : "keys"}` : `${keys.length} 个 Key`;
  $("#keyRows").innerHTML = keys.length ? keys.map(key => `
    <tr>
      <td><input type="checkbox" class="key-check" data-id="${key.id}" aria-label="${t("route")} ${escapeHtml(key.name)}" ${state.draftKeyIds.has(key.id) ? "checked" : ""}></td>
      <td>${key.id}</td>
      <td>${escapeHtml(key.name)}</td>
      <td><span class="state-badge ${key.status === "active" ? "available" : "error"}">${escapeHtml(key.status === "active" ? t("available") : t("error"))}</span></td>
      <td>${key.groupId ?? "-"}</td>
      <td>${escapeHtml(translateServerText(key.groupName))}</td>
    </tr>`).join("") : `<tr><td class="empty-state" colspan="6">${t("refreshKeys")}</td></tr>`;
}

function updateSortIndicators() {
  $$(".sort-button").forEach(button => {
    button.querySelector("span").textContent = button.dataset.sort === state.sortField
      ? (state.sortDescending ? "↓" : "↑") : "";
  });
}

function renderDashboard(dashboard, syncSettings = false) {
  state.dashboard = dashboard;
  if (!dashboard.platforms.some(view => view.platform === state.activePlatform)) {
    state.activePlatform = dashboard.platforms[0]?.platform ?? null;
  }

  hydrateSettings(dashboard, syncSettings);

  const view = activeView(dashboard);
  $("#connectionSummary").textContent = dashboard.connectionSummary;
  $("#candidateSummary").textContent = translateServerText(view?.candidateSummary ?? `${t("target")}: -`);
  $("#strategyPlatform").textContent = view ? `${view.displayName} · ${translateServerText(view.status)}` : "";
  $("#autoRouting").checked = dashboard.autoRouting;
  $("#busyIndicator").hidden = !dashboard.isBusy && !state.requestInFlight;
  $$("#refreshButton, #dryRunButton, #routeButton, #saveButton").forEach(button => {
    button.disabled = dashboard.isBusy || state.requestInFlight;
  });
  $("#manualButton").disabled = dashboard.isBusy || state.requestInFlight || !state.selectedGroupId;

  renderPlatformTabs(dashboard.platforms);
  renderGroups(view?.groups ?? []);
  renderProviders(view?.providers ?? []);
  renderKeys(view?.keys ?? []);

  $("#statusText").textContent = translateServerText(dashboard.status);
  $("#statusDot").className = `status-dot ${dashboard.statusKind}`;
  $("#lastUpdated").textContent = dashboard.lastUpdatedAt ? `${t("updated")} ${formatDate(dashboard.lastUpdatedAt)}` : "";
  updateCredentialState(dashboard.settings);
  updateSecretControls(dashboard.settings);
}

function platformPayload(platform, draft) {
  const scope = displayNameOf(platform);
  const minimum = parseMultiplier(draft.minimumPriceMultiplier);
  const maximum = parseMultiplier(draft.maximumPriceMultiplier);
  if (!Number.isFinite(minimum) || !Number.isFinite(maximum) || minimum > maximum) {
    throw new Error(`${scope}: ${t("invalidRange")}`);
  }

  const stickiness = Number.parseFloat(draft.groupStickiness);
  if (!Number.isFinite(stickiness) || stickiness < 0) {
    throw new Error(`${scope}: ${t("invalidStickiness")}`);
  }

  return {
    platform,
    routingMode: draft.routingMode,
    groupStickiness: stickiness,
    minimumPriceMultiplier: minimum,
    maximumPriceMultiplier: maximum,
    confidenceImpact: readBounded(draft.confidenceImpact, 0, 2, t("invalidImpact"), scope),
    minimumConfidence: readBounded(draft.minimumConfidence, 0, 1, t("invalidMinimumConfidence"), scope)
  };
}

function settingsPayload() {
  capturePlatformDraft();
  const password = $("#password").value;
  const bearerToken = $("#bearerToken").value;
  return {
    baseUrl: $("#baseUrl").value.trim(),
    email: $("#email").value.trim(),
    password: password ? password : null,
    bearerToken: bearerToken ? bearerToken : null,
    clearPassword: state.clearPassword,
    clearBearerToken: state.clearToken,
    pollingIntervalSeconds: Number.parseInt($("#pollingInterval").value, 10),
    persistCredentials: $("#persistCredentials").checked,
    themeMode: $("#themeSelect").value,
    selectedKeyIds: [...state.draftKeyIds],
    blacklistedGroupIds: [...state.draftBlacklistIds],
    language: state.language === "en-US" ? "english" : "chinese",
    // 两个平台的阈值一起提交：只发当前标签会把另一个标签的设置写回旧值。
    platforms: Object.entries(state.draftPlatforms)
      .map(([platform, draft]) => platformPayload(platform, draft))
  };
}

async function runAction(path, options = {}) {
  if (state.requestInFlight) return;
  state.requestInFlight = true;
  if (state.dashboard) renderDashboard(state.dashboard);
  try {
    const dashboard = await api(path, { method: "POST", ...options });
    renderDashboard(dashboard);
  } catch (error) {
    showStatusError(error.message);
  } finally {
    state.requestInFlight = false;
    if (state.dashboard) renderDashboard(state.dashboard);
  }
}

function showStatusError(message) {
  $("#statusText").textContent = translateServerText(message);
  $("#statusDot").className = "status-dot error";
}

async function loadDashboard() {
  if (state.requestInFlight || $("#appShell").hidden) return;
  try {
    renderDashboard(await api("/api/dashboard"));
  } catch (error) {
    if (!$("#appShell").hidden) showStatusError(error.message);
  }
}

$("#loginForm").addEventListener("submit", async event => {
  event.preventDefault();
  $("#loginError").textContent = "";
  try {
    await api("/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ password: $("#webPassword").value })
    });
    $("#webPassword").value = "";
    showApp();
    renderDashboard(await api("/api/dashboard"), true);
  } catch (error) {
    $("#loginError").textContent = translateServerText(error.message);
  }
});

$("#toggleLoginPassword").addEventListener("click", () => {
  $("#webPassword").type = $("#webPassword").type === "password" ? "text" : "password";
});

$("#logoutButton").addEventListener("click", async () => {
  await api("/api/auth/logout", { method: "POST" }).catch(() => {});
  showLogin();
});

$("#saveButton").addEventListener("click", async () => {
  if (state.requestInFlight) return;
  state.requestInFlight = true;
  try {
    const dashboard = await api("/api/settings", { method: "PUT", body: JSON.stringify(settingsPayload()) });
    state.settingsHydrated = false;
    state.languageDirty = false;
    renderDashboard(dashboard, true);
  } catch (error) {
    showStatusError(error.message);
  } finally {
    state.requestInFlight = false;
    if (state.dashboard) renderDashboard(state.dashboard);
  }
});

$("#platformTabs").addEventListener("click", event => {
  const button = event.target.closest(".platform-tab");
  if (!button) return;
  const platform = button.dataset.platform;
  if (!platform || platform === state.activePlatform) return;
  capturePlatformDraft();
  state.activePlatform = platform;
  // 手动选中的分组属于上一个平台，切走就不再成立。
  state.selectedGroupId = null;
  applyPlatformDraft();
  if (state.dashboard) renderDashboard(state.dashboard);
});

$("#refreshButton").addEventListener("click", () => runAction("/api/actions/refresh"));
$("#dryRunButton").addEventListener("click", () => runAction("/api/actions/dry-run"));
$("#routeButton").addEventListener("click", () => runAction("/api/actions/route"));
$("#manualButton").addEventListener("click", () => {
  if (!state.selectedGroupId || !state.activePlatform) return;
  runAction("/api/actions/manual-route", {
    body: JSON.stringify({ groupId: state.selectedGroupId, platform: state.activePlatform })
  });
});

$("#autoRouting").addEventListener("change", async event => {
  if (state.requestInFlight) return;
  state.requestInFlight = true;
  try {
    const dashboard = await api("/api/auto-routing", {
      method: "PUT",
      body: JSON.stringify({ enabled: event.target.checked })
    });
    renderDashboard(dashboard);
  } catch (error) {
    event.target.checked = !event.target.checked;
    showStatusError(error.message);
  } finally {
    state.requestInFlight = false;
    if (state.dashboard) renderDashboard(state.dashboard);
  }
});

$("#themeSelect").addEventListener("change", event => applyTheme(event.target.value));
$("#languageSelect").addEventListener("change", event => {
  state.language = event.target.value === "en-US" ? "en-US" : "zh-CN";
  state.languageDirty = true;
  localStorage.setItem("ricktoken-language", state.language);
  applyLanguage();
  if (state.dashboard) renderDashboard(state.dashboard);
});
$("#baseUrl").addEventListener("input", event => { $("#visitSite").href = event.target.value; });
$("#password").addEventListener("input", () => {
  state.clearPassword = false;
  updateSecretControls(state.dashboard.settings);
});
$("#bearerToken").addEventListener("input", () => {
  state.clearToken = false;
  updateSecretControls(state.dashboard.settings);
});
$("#clearPassword").addEventListener("click", () => {
  $("#password").value = "";
  state.clearPassword = true;
  updateCredentialState(state.dashboard.settings);
  updateSecretControls(state.dashboard.settings);
});
$("#clearToken").addEventListener("click", () => {
  $("#bearerToken").value = "";
  state.clearToken = true;
  updateCredentialState(state.dashboard.settings);
  updateSecretControls(state.dashboard.settings);
});

$("#groupRows").addEventListener("change", event => {
  if (!event.target.classList.contains("blacklist-check")) return;
  const id = Number(event.target.dataset.id);
  event.target.checked ? state.draftBlacklistIds.add(id) : state.draftBlacklistIds.delete(id);
});

$("#keyRows").addEventListener("change", event => {
  if (!event.target.classList.contains("key-check")) return;
  const id = Number(event.target.dataset.id);
  event.target.checked ? state.draftKeyIds.add(id) : state.draftKeyIds.delete(id);
});

$("#providerRows").addEventListener("change", event => {
  if (event.target.name !== "providerSelection") return;
  state.selectedGroupId = Number(event.target.value);
  renderProviders(activeView(state.dashboard)?.providers ?? []);
});

$("#providerRows").addEventListener("click", event => {
  const row = event.target.closest(".provider-row");
  const radio = row?.querySelector('input[type="radio"]');
  if (!radio || radio.disabled || event.target === radio) return;
  radio.checked = true;
  radio.dispatchEvent(new Event("change", { bubbles: true }));
});

$$(".sort-button").forEach(button => button.addEventListener("click", () => {
  if (state.sortField === button.dataset.sort) {
    state.sortDescending = !state.sortDescending;
  } else {
    state.sortField = button.dataset.sort;
    state.sortDescending = ["confidence", "weightedScore"].includes(state.sortField);
  }
  renderProviders(activeView(state.dashboard)?.providers ?? []);
}));

async function initialize() {
  try {
    const auth = await api("/api/auth/status");
    if (!auth.authenticated) {
      showLogin();
      return;
    }
    showApp();
    renderDashboard(await api("/api/dashboard"), true);
  } catch {
    showLogin();
  }
}

applyLanguage();
initialize();
window.setInterval(loadDashboard, 3000);

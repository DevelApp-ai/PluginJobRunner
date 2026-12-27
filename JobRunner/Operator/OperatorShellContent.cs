namespace JobRunner.Operator
{
    /// <summary>
    /// Static operator assets. Every evidence value is loaded from same-origin
    /// read-only operator APIs or shown as unavailable. No example-data mode exists.
    /// </summary>
    internal static class OperatorShellContent
    {
        public const string Html = """
            <!doctype html>
            <html lang="en">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>PluginJobRunner operator</title>
                <link rel="stylesheet" href="/operator/assets/operator.css">
                <script src="/operator/assets/operator.js" defer></script>
            </head>
            <body>
                <a class="skip-link" href="#main-content">Skip to operator evidence</a>
                <header class="topbar">
                    <div>
                        <p class="eyebrow">PluginJobRunner</p>
                        <h1>Operator cockpit</h1>
                    </div>
                    <div class="header-actions">
                        <span class="badge current">CURRENT evidence</span>
                        <button id="refresh" type="button">Refresh evidence</button>
                    </div>
                </header>
                <nav class="nav" aria-label="Operator sections">
                    <a href="#health">Health</a>
                    <a href="#exceptions">Exceptions</a>
                    <a href="#ledger">Job ledger</a>
                    <a href="#schedules">Schedules</a>
                    <a href="#selected-job">Job detail</a>
                </nav>
                <main id="main-content" tabindex="-1">
                    <p class="notice"><strong>CURRENT</strong> labels live API evidence. <strong>PROPOSED</strong> labels unavailable controls, never example data presented as live.</p>
                    <noscript><p class="notice error">JavaScript is required to load operator evidence. No evidence is embedded in this page.</p></noscript>

                    <section id="health" class="panel" data-state="loading" tabindex="-1" aria-labelledby="health-title">
                        <div class="section-heading">
                            <h2 id="health-title">Health strip</h2>
                            <span class="badge current">CURRENT</span>
                        </div>
                        <p data-role="status" class="status" aria-live="polite">Loading health evidence...</p>
                        <div data-role="content" class="health-grid" hidden></div>
                    </section>

                    <section id="exceptions" class="panel" data-state="loading" tabindex="-1" aria-labelledby="exceptions-title">
                        <div class="section-heading">
                            <h2 id="exceptions-title">Failed-job exception queue</h2>
                            <span class="badge current">CURRENT ledger</span>
                        </div>
                        <p class="section-note">Server-side Failed filtering covers the ledger, not only the first browser page. A failed job is ledger evidence, not a health verdict.</p>
                        <p data-role="status" class="status" aria-live="polite">Loading failed-job evidence...</p>
                        <div data-role="content" hidden></div>
                    </section>

                    <section id="ledger" class="panel" data-state="loading" tabindex="-1" aria-labelledby="ledger-title">
                        <div class="section-heading">
                            <h2 id="ledger-title">Job ledger</h2>
                            <span class="badge current">CURRENT ledger</span>
                        </div>
                        <p id="ledger-note" class="section-note">Pending, Running, Success and Failed are stored ledger values. The current synchronous execute endpoints are not presented as a durable queue. Filters are exact and run on the server.</p>
                        <form id="ledger-filters" class="filter-form" aria-describedby="ledger-note" autocomplete="off">
                            <div class="filter-field">
                                <label for="filter-correlation">Correlation ID</label>
                                <input id="filter-correlation" name="correlationId" type="text" maxlength="128">
                            </div>
                            <div class="filter-field">
                                <label for="filter-trigger">Trigger ID</label>
                                <input id="filter-trigger" name="triggerId" type="text" maxlength="450">
                            </div>
                            <div class="filter-field">
                                <label for="filter-emitted-by">Emitted by</label>
                                <input id="filter-emitted-by" name="emittedBy" type="text" maxlength="256">
                            </div>
                            <div class="filter-field">
                                <label for="filter-executor">Executor</label>
                                <input id="filter-executor" name="executor" type="text" maxlength="256">
                            </div>
                            <div class="filter-field">
                                <label for="filter-job-status">Stored status</label>
                                <select id="filter-job-status" name="jobStatus">
                                    <option value="">All statuses</option>
                                    <option value="Pending">Pending</option>
                                    <option value="Running">Running</option>
                                    <option value="Success">Success</option>
                                    <option value="Failed">Failed</option>
                                </select>
                            </div>
                            <div class="filter-actions">
                                <button type="submit">Apply filters</button>
                                <button id="clear-filters" type="button">Clear filters</button>
                            </div>
                        </form>
                        <p data-role="status" class="status" aria-live="polite">Loading job ledger...</p>
                        <div data-role="content" hidden></div>
                    </section>

                    <section id="schedules" class="panel" data-state="loading" tabindex="-1" aria-labelledby="schedules-title">
                        <div class="section-heading">
                            <h2 id="schedules-title">Quartz schedule observer</h2>
                            <span class="badge current">CURRENT scheduler</span>
                        </div>
                        <p class="section-note">Quartz registrations are not Job ledger rows. HelloWorldJob is logging-only and must not appear as a ledger execution. Previous fire time is schedule metadata, not an execution outcome.</p>
                        <p class="section-note">Registered cron text is identification only and is never substituted for missing trigger metadata. Misfire and overlap behavior remain UNKNOWN. Schedule editing is PROPOSED and disabled.</p>
                        <form id="schedule-timezone-form" class="filter-form" autocomplete="off">
                            <div class="filter-field">
                                <label for="schedule-timezone">Display timezone</label>
                                <input id="schedule-timezone" name="displayTimeZone" type="text" maxlength="128" value="UTC" required>
                            </div>
                            <div class="filter-actions">
                                <button type="submit">Apply timezone</button>
                                <button id="schedule-refresh" type="button">Refresh schedules</button>
                            </div>
                        </form>
                        <p data-role="status" class="status" aria-live="polite">Loading Quartz schedule evidence...</p>
                        <div data-role="content" hidden></div>
                        <button id="schedule-editing" type="button" disabled title="No verified schedule mutation contract">Schedule editing unavailable</button>
                    </section>

                    <section id="selected-job" class="panel" data-state="empty" tabindex="-1" aria-labelledby="selected-job-title">
                        <div class="section-heading">
                            <h2 id="selected-job-title">Job correlation and evidence detail</h2>
                            <span class="badge current">CURRENT ledger</span>
                        </div>
                        <p class="section-note">Correlation, emitter, trigger and schedule metadata come from the selected stored row. Raw JobExecutionMessage appears before the proposed-action area. Missing values remain Not recorded.</p>
                        <p data-role="status" class="status" aria-live="polite">Select a ledger or failed-queue job to load its evidence.</p>
                        <div data-role="content" hidden></div>
                    </section>

                    <section class="panel proposed" aria-labelledby="proposed-title">
                        <div class="section-heading">
                            <h2 id="proposed-title">Safety controls</h2>
                            <span class="badge proposed">PROPOSED</span>
                        </div>
                        <p>Pause, resume, abort, retry, schedule editing, plugin refresh and circuit reset have no verified mutation contract in this slice. Delete row is a separate destructive action, is never labeled Abort, and is not exposed here.</p>
                        <button type="button" disabled title="No verified mutation contract">Mutation controls unavailable</button>
                    </section>
                </main>
                <footer>Read-only shell. Login and logout are owned by the trusted reverse proxy.</footer>
            </body>
            </html>
            """;

        public const string Css = """
            :root {
                color-scheme: light dark;
                --background: #101417;
                --panel: #182126;
                --text: #edf3f5;
                --muted: #b8c6cc;
                --border: #40515a;
                --accent: #7dd3fc;
                --current: #86efac;
                --proposed: #fcd34d;
                --error: #fca5a5;
                --focus: #fbbf24;
            }

            * { box-sizing: border-box; }
            [hidden] { display: none !important; }
            body {
                margin: 0;
                background: var(--background);
                color: var(--text);
                font: 1rem/1.5 system-ui, sans-serif;
            }
            button, a, input, select { font: inherit; }
            button {
                border: 1px solid var(--border);
                border-radius: .35rem;
                padding: .55rem .8rem;
                background: #263840;
                color: var(--text);
                cursor: pointer;
            }
            button:disabled { cursor: not-allowed; opacity: .6; }
            input, select {
                width: 100%;
                border: 1px solid var(--border);
                border-radius: .35rem;
                padding: .55rem .65rem;
                background: var(--background);
                color: var(--text);
            }
            a { color: var(--accent); }
            :focus-visible {
                outline: 3px solid var(--focus);
                outline-offset: 3px;
            }
            .skip-link {
                position: absolute;
                left: -999px;
                top: 1rem;
                z-index: 10;
                padding: .6rem;
                background: var(--panel);
            }
            .skip-link:focus { left: 1rem; }
            .topbar, .nav, main, footer {
                width: min(1180px, calc(100% - 2rem));
                margin-inline: auto;
            }
            .topbar {
                display: flex;
                justify-content: space-between;
                align-items: center;
                gap: 1rem;
                padding-block: 1.5rem;
            }
            h1, h2, h3, p { margin-top: 0; }
            h1 { margin-bottom: 0; }
            .eyebrow {
                margin-bottom: .2rem;
                color: var(--muted);
                text-transform: uppercase;
                letter-spacing: .08em;
                font-size: .8rem;
            }
            .header-actions, .section-heading, .pagination {
                display: flex;
                align-items: center;
                gap: .7rem;
                flex-wrap: wrap;
            }
            .section-heading { justify-content: space-between; }
            .nav {
                display: flex;
                gap: 1rem;
                align-items: center;
                flex-wrap: wrap;
                padding-block: .8rem;
                border-block: 1px solid var(--border);
            }
            main { padding-block: 1rem 2rem; }
            .notice, .panel {
                border: 1px solid var(--border);
                border-radius: .5rem;
                padding: 1rem;
                margin-bottom: 1rem;
                background: var(--panel);
            }
            .panel[data-state="loading"] { border-color: var(--accent); }
            .panel[data-state="empty"] { border-color: var(--muted); }
            .panel[data-state="error"] { border-color: var(--error); }
            .panel[data-state="degraded"] { border-color: var(--proposed); }
            .status { color: var(--muted); }
            .panel[data-state="error"] .status { color: var(--error); }
            .panel[data-state="degraded"] .status { color: var(--proposed); }
            .section-note, .generated, footer { color: var(--muted); }
            .badge {
                display: inline-block;
                border: 1px solid currentColor;
                border-radius: 999px;
                padding: .12rem .5rem;
                font-size: .78rem;
                font-weight: 700;
                white-space: nowrap;
            }
            .badge.current, .badge.healthy, .badge.ready { color: var(--current); }
            .badge.proposed, .badge.degraded, .badge.unknown, .badge.missing { color: var(--proposed); }
            .badge.unhealthy, .badge.failed, .badge.error, .badge.unavailable { color: var(--error); }
            .health-grid {
                display: grid;
                grid-template-columns: 1fr;
                gap: 1rem;
            }
            .health-card {
                min-width: 0;
                border: 1px solid var(--border);
                border-radius: .4rem;
                padding: .8rem;
            }
            .health-card h3 .badge { margin-left: .5rem; }
            .evidence-list, .exception-list {
                list-style: none;
                margin: 0;
                padding: 0;
            }
            .evidence-item {
                border-top: 1px solid var(--border);
                padding-block: .65rem;
            }
            .evidence-item .badge { margin-left: .5rem; }
            .job-button {
                display: block;
                width: 100%;
                margin-bottom: .6rem;
                text-align: left;
            }
            .job-title, .job-meta { display: block; }
            .job-meta { color: var(--muted); }
            .pagination { margin-top: 1rem; }
            .page-summary { color: var(--muted); }
            .filter-form {
                display: grid;
                grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
                gap: .8rem;
                align-items: end;
                margin-block: 1rem;
            }
            .filter-field {
                display: flex;
                min-width: 0;
                flex-direction: column;
                gap: .3rem;
            }
            .filter-field label { color: var(--muted); font-weight: 700; }
            .filter-actions {
                display: flex;
                align-items: center;
                flex-wrap: wrap;
                gap: .6rem;
            }
            .table-scroll { max-width: 100%; overflow-x: auto; }
            .ledger-table {
                width: 100%;
                min-width: 52rem;
                border-collapse: collapse;
            }
            .ledger-table caption {
                padding-bottom: .6rem;
                color: var(--muted);
                text-align: left;
            }
            .ledger-table th, .ledger-table td {
                border-bottom: 1px solid var(--border);
                padding: .6rem;
                text-align: left;
                vertical-align: top;
                overflow-wrap: anywhere;
            }
            .ledger-table thead th { color: var(--muted); }
            .ledger-table tbody th { font-weight: 400; }
            .ledger-job-button { white-space: nowrap; }
            .schedule-list { display: grid; gap: 1rem; margin-top: 1rem; }
            .schedule-card {
                min-width: 0;
                border: 1px solid var(--border);
                border-radius: .4rem;
                padding: .8rem;
            }
            .schedule-card h3 { margin-top: 0; overflow-wrap: anywhere; }
            .schedule-card h3 .badge { margin-left: .5rem; }
            .schedule-summary { margin-bottom: 1rem; }
            #schedule-editing { margin-top: 1rem; }
            .detail-list {
                display: grid;
                grid-template-columns: minmax(10rem, 1fr) 2fr;
                gap: .5rem 1rem;
            }
            .detail-list dt { color: var(--muted); }
            .detail-list dd { margin: 0; overflow-wrap: anywhere; }
            pre {
                white-space: pre-wrap;
                overflow-wrap: anywhere;
                padding: .7rem;
                background: var(--background);
                color: var(--text);
            }
            footer { padding-block: 1rem; }
            @media (min-width: 850px) {
                .health-grid { grid-template-columns: repeat(3, 1fr); }
            }
            @media (max-width: 600px) {
                .topbar { align-items: flex-start; flex-direction: column; }
                .filter-form { grid-template-columns: 1fr; }
                .detail-list { grid-template-columns: 1fr; }
                .detail-list dd { margin-bottom: .6rem; }
            }
            """;

        public const string JavaScript = """
            (function () {
                'use strict';

                var state = {
                    exceptionPage: 1,
                    selectionSerial: 0,
                    healthSerial: 0,
                    exceptionSerial: 0,
                    ledgerSerial: 0,
                    scheduleSerial: 0,
                    ledger: null,
                    scheduleTimeZone: 'UTC',
                    selectedJobId: null
                };
                var healthStatusNames = ['Healthy', 'Degraded', 'Unhealthy'];
                var jobStatusNames = ['Pending', 'Running', 'Success', 'Failed'];
                var ledgerFilterNames = ['correlationId', 'triggerId', 'emittedBy', 'executor', 'jobStatus'];
                var ledgerPageSize = 25;
                var maximumLedgerPage = 1000000;
                var maximumJobId = 2147483647;

                function byId(id) {
                    return document.getElementById(id);
                }

                function sectionContent(panelId) {
                    return byId(panelId).querySelector('[data-role="content"]');
                }

                function setState(panelId, stateName, message) {
                    var panel = byId(panelId);
                    panel.dataset.state = stateName;
                    var status = panel.querySelector('[data-role="status"]');
                    status.textContent = message;
                    status.hidden = stateName === 'ready';
                }

                function showContent(panelId, visible) {
                    sectionContent(panelId).hidden = !visible;
                }

                function makeElement(tagName, className, text) {
                    var node = document.createElement(tagName);
                    if (className) {
                        node.className = className;
                    }
                    if (text !== undefined && text !== null) {
                        node.textContent = String(text);
                    }
                    return node;
                }

                function statusName(value, names) {
                    if (typeof value === 'string' && value.length > 0) {
                        return value;
                    }
                    if (typeof value === 'number' && names[value]) {
                        return names[value];
                    }
                    return 'Unknown';
                }

                function statusClass(value, names) {
                    return statusName(value, names).toLowerCase();
                }

                function formatDate(value) {
                    if (!value) {
                        return 'Not recorded';
                    }
                    var date = new Date(value);
                    return Number.isNaN(date.getTime()) ? String(value) : date.toLocaleString();
                }

                function formatUtc(value) {
                    if (!value) {
                        return 'Not recorded';
                    }
                    var date = new Date(value);
                    return Number.isNaN(date.getTime()) ? String(value) : date.toISOString();
                }

                function formatZoned(value, timeZone) {
                    if (!value) {
                        return 'Not recorded';
                    }
                    var date = new Date(value);
                    if (Number.isNaN(date.getTime())) {
                        return String(value);
                    }
                    var zone = timeZone || 'UTC';
                    try {
                        return new Intl.DateTimeFormat(undefined, {
                            dateStyle: 'medium',
                            timeStyle: 'long',
                            timeZone: zone
                        }).format(date) + ' (' + zone + ')';
                    } catch (error) {
                        return String(value) + ' (timezone display unavailable: ' + errorText(error) + ')';
                    }
                }

                function formatValue(value) {
                    if (value === null || value === undefined || value === '') {
                        return 'Not recorded';
                    }
                    if (typeof value === 'object') {
                        return JSON.stringify(value);
                    }
                    return String(value);
                }

                function errorText(error) {
                    return error instanceof Error ? error.message : String(error);
                }

                async function getJson(url) {
                    var response = await fetch(url, {
                        credentials: 'same-origin',
                        cache: 'no-store',
                        headers: { 'Accept': 'application/json' }
                    });
                    if (!response.ok) {
                        throw new Error('HTTP ' + response.status);
                    }
                    return response.json();
                }

                function positiveInteger(value, maximum, fallback) {
                    if (!/^[1-9][0-9]*$/.test(value || '')) {
                        return fallback;
                    }
                    var parsed = Number(value);
                    return Number.isSafeInteger(parsed) && parsed <= maximum ? parsed : fallback;
                }

                function emptyLedger() {
                    return {
                        page: 1,
                        correlationId: '',
                        triggerId: '',
                        emittedBy: '',
                        executor: '',
                        jobStatus: ''
                    };
                }

                function appendLedgerFilters(params, ledger) {
                    ledgerFilterNames.forEach(function (name) {
                        if (ledger[name]) {
                            params.set(name, ledger[name]);
                        }
                    });
                }

                function readLocationState() {
                    var params = new URLSearchParams(window.location.search);
                    var ledger = emptyLedger();
                    ledger.page = positiveInteger(params.get('page'), maximumLedgerPage, 1);
                    ledgerFilterNames.forEach(function (name) {
                        ledger[name] = params.get(name) || '';
                    });
                    if (ledger.jobStatus && jobStatusNames.indexOf(ledger.jobStatus) < 0) {
                        ledger.jobStatus = '';
                    }
                    var scheduleTimeZone = params.get('scheduleTimeZone') || 'UTC';
                    if (!scheduleTimeZone.trim() || scheduleTimeZone.length > 128) {
                        scheduleTimeZone = 'UTC';
                    }
                    return {
                        ledger: ledger,
                        scheduleTimeZone: scheduleTimeZone,
                        selectedJobId: positiveInteger(params.get('job'), maximumJobId, 0)
                    };
                }

                function readFilterForm() {
                    var ledger = emptyLedger();
                    ledger.correlationId = byId('filter-correlation').value;
                    ledger.triggerId = byId('filter-trigger').value;
                    ledger.emittedBy = byId('filter-emitted-by').value;
                    ledger.executor = byId('filter-executor').value;
                    ledger.jobStatus = byId('filter-job-status').value;
                    return ledger;
                }

                function syncFilterForm() {
                    if (!state.ledger) {
                        return;
                    }
                    byId('filter-correlation').value = state.ledger.correlationId;
                    byId('filter-trigger').value = state.ledger.triggerId;
                    byId('filter-emitted-by').value = state.ledger.emittedBy;
                    byId('filter-executor').value = state.ledger.executor;
                    byId('filter-job-status').value = state.ledger.jobStatus;
                }

                function syncScheduleForm() {
                    byId('schedule-timezone').value = state.scheduleTimeZone || 'UTC';
                }

                function applyLocationState() {
                    var locationState = readLocationState();
                    state.ledger = locationState.ledger;
                    state.scheduleTimeZone = locationState.scheduleTimeZone;
                    state.selectedJobId = locationState.selectedJobId || null;
                    syncFilterForm();
                    syncScheduleForm();
                }

                function writeLocationState() {
                    if (!state.ledger) {
                        return;
                    }
                    var params = new URLSearchParams();
                    params.set('page', String(state.ledger.page));
                    params.set('pageSize', String(ledgerPageSize));
                    appendLedgerFilters(params, state.ledger);
                    if (state.scheduleTimeZone && state.scheduleTimeZone !== 'UTC') {
                        params.set('scheduleTimeZone', state.scheduleTimeZone);
                    }
                    if (state.selectedJobId) {
                        params.set('job', String(state.selectedJobId));
                    }
                    var query = params.toString();
                    var url = window.location.pathname + (query ? '?' + query : '') + window.location.hash;
                    window.history.pushState(null, '', url);
                }

                function ledgerUrl() {
                    var params = new URLSearchParams();
                    params.set('page', String(state.ledger.page));
                    params.set('pageSize', String(ledgerPageSize));
                    appendLedgerFilters(params, state.ledger);
                    return '/api/operator/jobs?' + params.toString();
                }

                function scheduleUrl() {
                    return '/api/operator/schedules?displayTimeZone=' +
                        encodeURIComponent(state.scheduleTimeZone || 'UTC');
                }

                function healthCard(title, group) {
                    var card = makeElement('article', 'health-card');
                    var heading = makeElement('h3', '', title);
                    heading.appendChild(makeElement(
                        'span',
                        'badge ' + statusClass(group.status, healthStatusNames),
                        statusName(group.status, healthStatusNames)));
                    card.appendChild(heading);
                    if (group.description) {
                        card.appendChild(makeElement('p', '', group.description));
                    }

                    var entries = Array.isArray(group.entries) ? group.entries : [];
                    var list = makeElement('ul', 'evidence-list');
                    entries.forEach(function (entry) {
                        var item = makeElement('li', 'evidence-item');
                        item.appendChild(makeElement('strong', '', entry.name || 'Unnamed check'));
                        item.appendChild(makeElement(
                            'span',
                            'badge ' + statusClass(entry.status, healthStatusNames),
                            statusName(entry.status, healthStatusNames)));
                        if (entry.description) {
                            item.appendChild(makeElement('p', '', entry.description));
                        }
                        if (entry.exception) {
                            var details = makeElement('details', '');
                            details.appendChild(makeElement('summary', '', 'Exception evidence'));
                            details.appendChild(makeElement('pre', '',
                                formatValue(entry.exception.type) + '\n' +
                                formatValue(entry.exception.message) + '\n' +
                                formatValue(entry.exception.stackTrace)));
                            item.appendChild(details);
                        }
                        list.appendChild(item);
                    });
                    if (entries.length === 0) {
                        list.appendChild(makeElement('li', '', 'No entries in this group.'));
                    }
                    card.appendChild(list);
                    return card;
                }

                async function loadHealth() {
                    var serial = ++state.healthSerial;
                    setState('health', 'loading', 'Loading health evidence...');
                    showContent('health', false);
                    try {
                        var overview = await getJson('/api/operator/overview');
                        if (serial !== state.healthSerial) {
                            return;
                        }
                        var groups = [
                            { title: 'Aggregate', value: overview.aggregate },
                            { title: 'Liveness', value: overview.liveness },
                            { title: 'Readiness', value: overview.readiness }
                        ].filter(function (item) { return item.value; });
                        var target = sectionContent('health');
                        target.replaceChildren();
                        var statusValues = [];
                        var entryCount = 0;
                        groups.forEach(function (item) {
                            target.appendChild(healthCard(item.title, item.value));
                            statusValues.push(item.value.status);
                            var entries = Array.isArray(item.value.entries) ? item.value.entries : [];
                            entryCount += entries.length;
                            entries.forEach(function (entry) { statusValues.push(entry.status); });
                        });
                        target.appendChild(makeElement(
                            'p',
                            'generated',
                            'Generated ' + formatDate(overview.generatedAtUtc)));
                        showContent('health', true);

                        var names = statusValues.map(function (value) {
                            return statusName(value, healthStatusNames);
                        });
                        if (groups.length === 0 || entryCount === 0) {
                            setState('health', 'empty', 'No health entries were returned.');
                        } else if (names.indexOf('Unhealthy') >= 0) {
                            setState('health', 'error', 'Health evidence contains Unhealthy checks.');
                        } else if (names.indexOf('Degraded') >= 0 || names.indexOf('Unknown') >= 0) {
                            setState('health', 'degraded', 'Health evidence is Degraded or incomplete. Inspect every group.');
                        } else {
                            setState('health', 'ready', '');
                        }
                    } catch (error) {
                        if (serial !== state.healthSerial) {
                            return;
                        }
                        setState('health', 'error', 'Health evidence could not be loaded. ' + errorText(error));
                        showContent('health', false);
                    }
                }

                function jobButton(job) {
                    var button = makeElement('button', 'job-button');
                    button.type = 'button';
                    button.setAttribute('aria-label', 'Select job ' + formatValue(job.jobId));
                    button.appendChild(makeElement(
                        'span',
                        'job-title',
                        'Job #' + formatValue(job.jobId) + ' | ' + statusName(job.jobStatus, jobStatusNames)));
                    button.appendChild(makeElement(
                        'span',
                        'job-meta',
                        formatValue(job.jobExecutor) + ' | ' + formatDate(job.enqueued)));
                    button.appendChild(makeElement(
                        'span',
                        'job-meta',
                        formatValue(job.jobExecutionMessage)));
                    button.addEventListener('click', function () { selectJob(job.jobId, true, true); });
                    return button;
                }

                async function loadExceptions(page, moveFocus) {
                    var serial = ++state.exceptionSerial;
                    state.exceptionPage = page;
                    setState('exceptions', 'loading', 'Loading failed-job evidence...');
                    showContent('exceptions', false);
                    try {
                        var data = await getJson(
                            '/api/operator/jobs?page=' + encodeURIComponent(page) +
                            '&pageSize=200&jobStatus=Failed');
                        if (serial !== state.exceptionSerial) {
                            return;
                        }
                        var items = Array.isArray(data.items) ? data.items : [];
                        var target = sectionContent('exceptions');
                        target.replaceChildren();
                        var list = makeElement('div', 'exception-list');
                        items.forEach(function (job) { list.appendChild(jobButton(job)); });
                        target.appendChild(list);
                        target.appendChild(makeElement(
                            'p',
                            '',
                            formatValue(data.totalCount) + ' failed job(s) in ledger evidence.'));

                        var pagination = makeElement('div', 'pagination');
                        var previous = makeElement('button', '', 'Previous');
                        previous.type = 'button';
                        previous.disabled = !data.hasPrevious;
                        previous.addEventListener('click', function () {
                            loadExceptions(state.exceptionPage - 1, true);
                        });
                        var next = makeElement('button', '', 'Next');
                        next.type = 'button';
                        next.disabled = !data.hasNext;
                        next.addEventListener('click', function () {
                            loadExceptions(state.exceptionPage + 1, true);
                        });
                        pagination.appendChild(previous);
                        pagination.appendChild(makeElement(
                            'span',
                            '',
                            'Page ' + formatValue(data.page) + ' of ' + formatValue(data.totalPages)));
                        pagination.appendChild(next);
                        target.appendChild(pagination);
                        showContent('exceptions', true);

                        if (items.length === 0) {
                            setState('exceptions', 'empty', 'No failed jobs on this page.');
                        } else {
                            setState('exceptions', 'ready', '');
                        }
                        if (moveFocus) {
                            byId('exceptions').focus();
                        }
                    } catch (error) {
                        if (serial !== state.exceptionSerial) {
                            return;
                        }
                        setState('exceptions', 'error', 'Failed-job evidence could not be loaded. ' + errorText(error));
                        showContent('exceptions', false);
                    }
                }

                function renderLedger(data) {
                    var target = sectionContent('ledger');
                    target.replaceChildren();
                    var items = Array.isArray(data.items) ? data.items : [];
                    var scroll = makeElement('div', 'table-scroll');
                    scroll.tabIndex = 0;
                    scroll.setAttribute('role', 'region');
                    scroll.setAttribute('aria-label', 'Job ledger table');
                    var table = makeElement('table', 'ledger-table');
                    table.appendChild(makeElement(
                        'caption',
                        '',
                        formatValue(data.totalCount) + ' stored job(s) returned by the current filters.'));

                    var thead = makeElement('thead', '');
                    var headerRow = makeElement('tr', '');
                    ['Job', 'Status', 'Enqueued', 'Correlation ID', 'Trigger ID', 'Executor'].forEach(function (label) {
                        var header = makeElement('th', '', label);
                        header.setAttribute('scope', 'col');
                        headerRow.appendChild(header);
                    });
                    thead.appendChild(headerRow);
                    table.appendChild(thead);

                    var tbody = makeElement('tbody', '');
                    items.forEach(function (job) {
                        var row = makeElement('tr', '');
                        var jobHeader = makeElement('th', '');
                        jobHeader.setAttribute('scope', 'row');
                        var button = makeElement('button', 'ledger-job-button', 'Job #' + formatValue(job.jobId));
                        button.type = 'button';
                        button.setAttribute('aria-label', 'Select job ' + formatValue(job.jobId) + ' evidence');
                        button.addEventListener('click', function () { selectJob(job.jobId, true, true); });
                        jobHeader.appendChild(button);
                        row.appendChild(jobHeader);

                        var statusCell = makeElement('td', '');
                        statusCell.appendChild(makeElement(
                            'span',
                            'badge ' + statusClass(job.jobStatus, jobStatusNames),
                            statusName(job.jobStatus, jobStatusNames)));
                        row.appendChild(statusCell);
                        row.appendChild(makeElement('td', '', formatDate(job.enqueued)));
                        row.appendChild(makeElement('td', '', formatValue(job.correlationId)));
                        row.appendChild(makeElement('td', '', formatValue(job.triggerId)));
                        row.appendChild(makeElement('td', '', formatValue(job.jobExecutor)));
                        tbody.appendChild(row);
                    });
                    table.appendChild(tbody);
                    scroll.appendChild(table);
                    target.appendChild(scroll);

                    var currentPage = positiveInteger(String(data.page), maximumLedgerPage, state.ledger.page);
                    var pagination = makeElement('nav', 'pagination');
                    pagination.setAttribute('aria-label', 'Job ledger pages');
                    var previous = makeElement('button', '', 'Previous');
                    previous.type = 'button';
                    previous.disabled = !(data.hasPrevious || currentPage > 1);
                    previous.addEventListener('click', function () {
                        state.ledger.page = Math.max(1, currentPage - 1);
                        writeLocationState();
                        loadLedger(true);
                    });
                    var next = makeElement('button', '', 'Next');
                    next.type = 'button';
                    next.disabled = !data.hasNext;
                    next.addEventListener('click', function () {
                        state.ledger.page = Math.min(maximumLedgerPage, currentPage + 1);
                        writeLocationState();
                        loadLedger(true);
                    });
                    var pageSummary = data.totalPages === 0
                        ? 'No pages'
                        : 'Page ' + formatValue(data.page) + ' of ' + formatValue(data.totalPages);
                    pagination.appendChild(previous);
                    pagination.appendChild(makeElement('span', 'page-summary', pageSummary));
                    pagination.appendChild(next);
                    target.appendChild(pagination);
                    showContent('ledger', true);

                    if (items.length === 0) {
                        setState('ledger', 'empty', 'No jobs match these filters on this page.');
                    } else {
                        setState('ledger', 'ready', '');
                    }
                }

                async function loadLedger(moveFocus) {
                    if (!state.ledger) {
                        return;
                    }
                    var serial = ++state.ledgerSerial;
                    setState('ledger', 'loading', 'Loading job ledger...');
                    showContent('ledger', false);
                    try {
                        var data = await getJson(ledgerUrl());
                        if (serial !== state.ledgerSerial) {
                            return;
                        }
                        renderLedger(data);
                        if (moveFocus) {
                            byId('ledger').focus();
                        }
                    } catch (error) {
                        if (serial !== state.ledgerSerial) {
                            return;
                        }
                        setState('ledger', 'error', 'Job ledger could not be loaded. ' + errorText(error));
                        showContent('ledger', false);
                        if (moveFocus) {
                            byId('ledger').focus();
                        }
                    }
                }

                function appendDefinition(list, term, value) {
                    list.appendChild(makeElement('dt', '', term));
                    list.appendChild(makeElement('dd', '', formatValue(value)));
                }

                function scheduleCard(schedule, displayTimeZone, schedulerEvidenceAvailable) {
                    var card = makeElement('article', 'schedule-card');
                    var heading = makeElement('h3', '', schedule.jobType || 'Unnamed Quartz registration');
                    heading.appendChild(makeElement(
                        'span',
                        'badge ' + statusClass(schedule.evidenceStatus, []),
                        statusName(schedule.evidenceStatus, [])));
                    card.appendChild(heading);
                    card.appendChild(makeElement('p', 'section-note', formatValue(schedule.evidenceMessage)));

                    var canShowTriggerMetadata = schedulerEvidenceAvailable &&
                        ['Ready', 'Degraded', 'Unknown'].indexOf(schedule.evidenceStatus) >= 0;
                    var unknownTrigger = 'UNKNOWN: no trigger metadata was read.';
                    var list = makeElement('dl', 'detail-list');
                    appendDefinition(list, 'Trigger ID', schedule.triggerId);
                    appendDefinition(list, 'Trigger group', schedule.triggerGroup);
                    appendDefinition(list, 'Registered cron (registration only)', schedule.registeredCronExpression);
                    appendDefinition(list, 'Trigger type', canShowTriggerMetadata ? schedule.triggerType : unknownTrigger);
                    appendDefinition(list, 'Actual cron expression', canShowTriggerMetadata ? schedule.cronExpression : unknownTrigger);
                    appendDefinition(list, 'Trigger timezone', canShowTriggerMetadata ? schedule.triggerTimeZone : unknownTrigger);
                    appendDefinition(list, 'Repeat interval', canShowTriggerMetadata ? schedule.repeatInterval : unknownTrigger);
                    appendDefinition(list, 'Repeat count', canShowTriggerMetadata ? schedule.repeatCount : unknownTrigger);
                    appendDefinition(
                        list,
                        'Next fire (UTC)',
                        canShowTriggerMetadata ? formatUtc(schedule.nextFireAtUtc) : unknownTrigger);
                    appendDefinition(
                        list,
                        'Next fire (display timezone)',
                        canShowTriggerMetadata
                            ? formatZoned(schedule.nextFireAtDisplay, displayTimeZone)
                            : unknownTrigger);
                    appendDefinition(
                        list,
                        'Previous fire (UTC; schedule metadata only)',
                        canShowTriggerMetadata ? formatUtc(schedule.previousFireAtUtc) : unknownTrigger);
                    appendDefinition(
                        list,
                        'Last outcome (UTC)',
                        schedule.lastOutcomeAtUtc
                            ? formatUtc(schedule.lastOutcomeAtUtc)
                            : 'UNKNOWN: no joined ledger outcome.');
                    card.appendChild(list);
                    card.appendChild(makeElement('p', 'section-note', 'Outcome: ' + formatValue(schedule.outcomeEvidence)));
                    card.appendChild(makeElement('p', 'section-note', 'Execution: ' + formatValue(schedule.executionEvidence)));
                    card.appendChild(makeElement('p', 'section-note', 'Misfire: ' + formatValue(schedule.misfireEvidence)));
                    card.appendChild(makeElement('p', 'section-note', 'Overlap: ' + formatValue(schedule.overlapEvidence)));
                    card.appendChild(makeElement('p', 'section-note', 'Editing: ' + formatValue(schedule.editingStatus)));
                    return card;
                }

                function renderSchedules(data) {
                    var target = sectionContent('schedules');
                    target.replaceChildren();
                    var summary = makeElement('dl', 'detail-list schedule-summary');
                    appendDefinition(summary, 'Scheduler status', data.schedulerStatus);
                    appendDefinition(summary, 'Scheduler started', data.schedulerStarted === true ? 'Yes' : 'No');
                    appendDefinition(summary, 'Display timezone', data.displayTimeZone);
                    appendDefinition(summary, 'Registered schedules', data.registeredScheduleCount);
                    appendDefinition(summary, 'Generated (UTC)', formatUtc(data.generatedAtUtc));
                    target.appendChild(summary);
                    if (data.schedulerMessage) {
                        target.appendChild(makeElement('p', 'section-note', data.schedulerMessage));
                    }

                    var items = Array.isArray(data.items) ? data.items : [];
                    if (items.length === 0) {
                        target.appendChild(makeElement(
                            'p',
                            '',
                            'No Quartz schedule rows were returned. Ledger rows are separate evidence.'));
                    } else {
                        var list = makeElement('div', 'schedule-list');
                        items.forEach(function (schedule) {
                            list.appendChild(scheduleCard(
                                schedule,
                                data.displayTimeZone || state.scheduleTimeZone,
                                data.schedulerStatus !== 'Unavailable'));
                        });
                        target.appendChild(list);
                    }
                    showContent('schedules', true);

                    var unavailable = data.schedulerStatus === 'Unavailable';
                    var incomplete = data.schedulerStarted !== true ||
                        data.schedulerStatus !== 'Started' ||
                        items.length !== data.registeredScheduleCount ||
                        items.some(function (schedule) { return schedule.evidenceStatus !== 'Ready'; });
                    if (unavailable) {
                        setState(
                            'schedules',
                            'degraded',
                            'Scheduler evidence is unavailable. No trigger metadata is claimed while scheduler evidence is unavailable.');
                    } else if (incomplete) {
                        setState(
                            'schedules',
                            'degraded',
                            'Schedule evidence is Degraded or incomplete. Inspect each registration; missing values remain UNKNOWN.');
                    } else if (items.length === 0) {
                        setState('schedules', 'empty', 'No Quartz schedules are registered.');
                    } else {
                        setState('schedules', 'ready', '');
                    }
                }

                async function loadSchedules(moveFocus) {
                    var serial = ++state.scheduleSerial;
                    var requestedTimeZone = state.scheduleTimeZone || 'UTC';
                    setState('schedules', 'loading', 'Loading Quartz schedule evidence...');
                    showContent('schedules', false);
                    try {
                        var data = await getJson(scheduleUrl());
                        if (serial !== state.scheduleSerial || requestedTimeZone !== state.scheduleTimeZone) {
                            return;
                        }
                        renderSchedules(data);
                        if (moveFocus) {
                            byId('schedules').focus();
                        }
                    } catch (error) {
                        if (serial !== state.scheduleSerial || requestedTimeZone !== state.scheduleTimeZone) {
                            return;
                        }
                        setState('schedules', 'error', 'Schedule evidence could not be loaded. ' + errorText(error));
                        showContent('schedules', false);
                        if (moveFocus) {
                            byId('schedules').focus();
                        }
                    }
                }

                function renderJob(job, moveFocus) {
                    var target = sectionContent('selected-job');
                    target.replaceChildren();
                    var list = makeElement('dl', 'detail-list');
                    appendDefinition(list, 'Job ID', job.jobId);
                    appendDefinition(list, 'Stored status', statusName(job.jobStatus, jobStatusNames));
                    appendDefinition(list, 'Executor', job.jobExecutor);
                    appendDefinition(list, 'Enqueued', formatDate(job.enqueued));
                    appendDefinition(list, 'Duration', job.jobExecutionDuration);
                    appendDefinition(list, 'Correlation ID', job.correlationId);
                    appendDefinition(list, 'Emitted by', job.emittedBy);
                    appendDefinition(list, 'Trigger ID', job.triggerId);
                    appendDefinition(list, 'Trigger expression', job.triggerExpression);
                    appendDefinition(list, 'Next fire', formatDate(job.nextFireAtUtc));
                    appendDefinition(list, 'Last outcome', formatDate(job.lastOutcomeAtUtc));
                    target.appendChild(list);
                    target.appendChild(makeElement('h3', '', 'Raw JobExecutionMessage'));
                    var message = makeElement('pre', '', formatValue(job.jobExecutionMessage));
                    message.setAttribute('aria-label', 'Raw JobExecutionMessage');
                    target.appendChild(message);
                    showContent('selected-job', true);
                    if (statusName(job.jobStatus, jobStatusNames) === 'Failed') {
                        setState(
                            'selected-job',
                            'degraded',
                            'Selected job is Failed. This is ledger evidence, not a health verdict.');
                    } else {
                        setState('selected-job', 'ready', '');
                    }
                    if (moveFocus) {
                        byId('selected-job').focus();
                    }
                }

                async function selectJob(jobId, updateUrl, moveFocus) {
                    var normalizedId = positiveInteger(String(jobId), maximumJobId, 0);
                    if (!normalizedId) {
                        clearSelection(updateUrl);
                        return;
                    }
                    var serial = ++state.selectionSerial;
                    state.selectedJobId = normalizedId;
                    if (updateUrl) {
                        writeLocationState();
                    }
                    setState('selected-job', 'loading', 'Loading job ' + formatValue(normalizedId) + '...');
                    showContent('selected-job', false);
                    try {
                        var job = await getJson('/api/operator/jobs/' + encodeURIComponent(normalizedId));
                        if (serial === state.selectionSerial) {
                            renderJob(job, moveFocus);
                        }
                    } catch (error) {
                        if (serial === state.selectionSerial) {
                            setState('selected-job', 'error', 'Job evidence could not be loaded. ' + errorText(error));
                            showContent('selected-job', false);
                            if (moveFocus) {
                                byId('selected-job').focus();
                            }
                        }
                    }
                }

                function clearSelection(updateUrl) {
                    state.selectionSerial += 1;
                    state.selectedJobId = null;
                    if (updateUrl) {
                        writeLocationState();
                    }
                    setState('selected-job', 'empty', 'Select a ledger or failed-queue job to load its evidence.');
                    showContent('selected-job', false);
                    sectionContent('selected-job').replaceChildren();
                }

                function refresh() {
                    syncScheduleForm();
                    loadHealth();
                    loadExceptions(1, false);
                    loadLedger(false);
                    loadSchedules(false);
                    if (state.selectedJobId) {
                        selectJob(state.selectedJobId, false, false);
                    } else {
                        clearSelection(false);
                    }
                }

                function restoreLocation() {
                    applyLocationState();
                    loadLedger(false);
                    loadSchedules(false);
                    if (state.selectedJobId) {
                        selectJob(state.selectedJobId, false, false);
                    } else {
                        clearSelection(false);
                    }
                }

                document.addEventListener('DOMContentLoaded', function () {
                    applyLocationState();
                    byId('refresh').addEventListener('click', refresh);
                    byId('ledger-filters').addEventListener('submit', function (event) {
                        event.preventDefault();
                        state.ledger = readFilterForm();
                        writeLocationState();
                        loadLedger(true);
                    });
                    byId('clear-filters').addEventListener('click', function () {
                        state.ledger = emptyLedger();
                        syncFilterForm();
                        writeLocationState();
                        loadLedger(true);
                    });
                    byId('schedule-timezone-form').addEventListener('submit', function (event) {
                        event.preventDefault();
                        var timeZone = byId('schedule-timezone').value.trim();
                        if (!timeZone || timeZone.length > 128) {
                            state.scheduleSerial += 1;
                            setState('schedules', 'error', 'Display timezone must be non-blank and at most 128 characters.');
                            showContent('schedules', false);
                            return;
                        }
                        state.scheduleTimeZone = timeZone;
                        writeLocationState();
                        loadSchedules(true);
                    });
                    byId('schedule-refresh').addEventListener('click', function () {
                        syncScheduleForm();
                        loadSchedules(true);
                    });
                    window.addEventListener('popstate', restoreLocation);
                    refresh();
                });
            }());
            """;
    }
}

namespace JobRunner.Operator
{
    /// <summary>
    /// Static A-shell assets. The shell has no example-data mode: every evidence
    /// value is loaded from the same-origin operator APIs or shown as unavailable.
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
                    <a href="#selected-job">Selected job</a>
                    <button type="button" disabled title="No verified mutation contract">PROPOSED actions</button>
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

                    <section id="selected-job" class="panel" data-state="empty" tabindex="-1" aria-labelledby="selected-job-title">
                        <div class="section-heading">
                            <h2 id="selected-job-title">Selected-job summary</h2>
                            <span class="badge current">CURRENT ledger</span>
                        </div>
                        <p data-role="status" class="status" aria-live="polite">Select a failed job to load its summary.</p>
                        <div data-role="content" hidden></div>
                    </section>

                    <section class="panel proposed" aria-labelledby="proposed-title">
                        <div class="section-heading">
                            <h2 id="proposed-title">Safety controls</h2>
                            <span class="badge proposed">PROPOSED</span>
                        </div>
                        <p>Pause, resume, abort, retry, schedule editing, plugin refresh and circuit reset have no verified mutation contract in this slice.</p>
                        <button type="button" disabled>Mutation controls unavailable</button>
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
            button, a { font: inherit; }
            button {
                border: 1px solid var(--border);
                border-radius: .35rem;
                padding: .55rem .8rem;
                background: #263840;
                color: var(--text);
                cursor: pointer;
            }
            button:disabled { cursor: not-allowed; opacity: .6; }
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
            .badge.current, .badge.healthy { color: var(--current); }
            .badge.proposed, .badge.degraded, .badge.unknown { color: var(--proposed); }
            .badge.unhealthy, .badge.failed, .badge.error { color: var(--error); }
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
                    exceptionSerial: 0
                };
                var healthStatusNames = ['Healthy', 'Degraded', 'Unhealthy'];
                var jobStatusNames = ['Pending', 'Running', 'Success', 'Failed'];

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
                    button.addEventListener('click', function () { selectJob(job.jobId); });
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

                function appendDefinition(list, term, value) {
                    list.appendChild(makeElement('dt', '', term));
                    list.appendChild(makeElement('dd', '', formatValue(value)));
                }

                function renderJob(job) {
                    var target = sectionContent('selected-job');
                    target.replaceChildren();
                    var list = makeElement('dl', 'detail-list');
                    appendDefinition(list, 'Job ID', job.jobId);
                    appendDefinition(list, 'Status', statusName(job.jobStatus, jobStatusNames));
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
                    target.appendChild(makeElement('h3', '', 'Execution message'));
                    target.appendChild(makeElement('pre', '', formatValue(job.jobExecutionMessage)));
                    showContent('selected-job', true);
                    if (statusName(job.jobStatus, jobStatusNames) === 'Failed') {
                        setState(
                            'selected-job',
                            'degraded',
                            'Selected job is Failed. This is ledger evidence, not a health verdict.');
                    } else {
                        setState('selected-job', 'ready', '');
                    }
                    byId('selected-job').focus();
                }

                async function selectJob(jobId) {
                    var serial = ++state.selectionSerial;
                    setState('selected-job', 'loading', 'Loading job ' + formatValue(jobId) + '...');
                    showContent('selected-job', false);
                    try {
                        var job = await getJson('/api/operator/jobs/' + encodeURIComponent(jobId));
                        if (serial === state.selectionSerial) {
                            renderJob(job);
                        }
                    } catch (error) {
                        if (serial === state.selectionSerial) {
                            setState('selected-job', 'error', 'Job evidence could not be loaded. ' + errorText(error));
                            showContent('selected-job', false);
                        }
                    }
                }

                function clearSelection() {
                    state.selectionSerial += 1;
                    setState('selected-job', 'empty', 'Select a failed job to load its summary.');
                    showContent('selected-job', false);
                    sectionContent('selected-job').replaceChildren();
                }

                function refresh() {
                    clearSelection();
                    loadHealth();
                    loadExceptions(1, false);
                }

                document.addEventListener('DOMContentLoaded', function () {
                    byId('refresh').addEventListener('click', refresh);
                    refresh();
                });
            }());
            """;
    }
}

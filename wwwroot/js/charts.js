// Thin Chart.js interop layer called from Blazor via IJSRuntime.
// Chart.js itself is loaded locally from wwwroot/js/chart.umd.js (see App.razor).
window.zellburyCharts = (function () {
    const instances = {};
    const INK = '#161a23';
    const GRID = '#dbe0e8';
    const ACCENT = '#2f5fd6';

    function destroy(canvasId) {
        if (instances[canvasId]) {
            instances[canvasId].destroy();
            delete instances[canvasId];
        }
    }

    // NOTE: maintainAspectRatio must be false whenever we set an explicit canvas
    // height (e.g. the Gantt chart's height scales with the number of customers).
    // Chart.js otherwise recalculates the canvas height from its own default
    // aspect ratio and silently overrides the height we asked for.
    function baseOptions(yTitle, xTitle) {
        return {
            responsive: true,
            maintainAspectRatio: false,
            animation: { duration: 200 },
            plugins: { legend: { display: true, position: 'top', labels: { color: INK, font: { size: 11 } } } },
            scales: {
                x: { title: { display: !!xTitle, text: xTitle || '', color: INK }, ticks: { color: INK, font: { size: 10 }, maxTicksLimit: 12, maxRotation: 0 }, grid: { color: GRID } },
                y: { title: { display: !!yTitle, text: yTitle || '', color: INK }, beginAtZero: true, ticks: { color: INK, font: { size: 10 } }, grid: { color: GRID } }
            }
        };
    }

    // Generic line chart. series = [{ label, data: number[], color, dashed? }]
    function renderLineChart(canvasId, labels, series, yTitle, xTitle, stepped) {
        destroy(canvasId);
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        instances[canvasId] = new Chart(ctx, {
            type: 'line',
            data: {
                labels: labels,
                datasets: series.map(s => ({
                    label: s.label,
                    data: s.data,
                    borderColor: s.color || '#2f5fd6',
                    backgroundColor: (s.color || '#2f5fd6') + '1f',
                    borderWidth: s.dashed ? 1.5 : 2,
                    borderDash: s.dashed ? [6, 4] : [],
                    pointRadius: 0,
                    tension: stepped ? 0 : 0.15,
                    stepped: !!stepped,
                    fill: !s.dashed
                }))
            },
            options: baseOptions(yTitle, xTitle)
        });
    }

    // Grouped bar chart comparing two series (e.g. theoretical vs simulated, or Male vs Female).
    function renderBarComparison(canvasId, labels, dataA, dataB, labelA, labelB, yTitle) {
        destroy(canvasId);
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        instances[canvasId] = new Chart(ctx, {
            type: 'bar',
            data: {
                labels: labels,
                datasets: [
                    { label: labelA, data: dataA, backgroundColor: '#161a23' },
                    { label: labelB, data: dataB, backgroundColor: '#2f5fd6' }
                ]
            },
            options: baseOptions(yTitle, '')
        });
    }

    // Per-customer bar chart (e.g. wait time or turnaround time per customer).
    function renderBarChart(canvasId, labels, values, label, yTitle, xTitle, color) {
        destroy(canvasId);
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        instances[canvasId] = new Chart(ctx, {
            type: 'bar',
            data: { labels: labels, datasets: [{ label: label, data: values, backgroundColor: color || ACCENT }] },
            options: baseOptions(yTitle, xTitle)
        });
    }

    // Two series on two y axes: arrival time (left) and inter-arrival time (right) against customer number.
    function renderDualAxis(canvasId, labels, left, right, leftLabel, rightLabel, xTitle) {
        destroy(canvasId);
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        const o = baseOptions(leftLabel, xTitle);
        o.scales.y1 = { position: 'right', beginAtZero: true, title: { display: true, text: rightLabel, color: INK },
                        ticks: { color: INK, font: { size: 10 } }, grid: { drawOnChartArea: false } };
        instances[canvasId] = new Chart(ctx, {
            type: 'line',
            data: { labels: labels, datasets: [
                { label: leftLabel, data: left, borderColor: ACCENT, backgroundColor: ACCENT, borderWidth: 2, pointRadius: 1.5, yAxisID: 'y', tension: 0 },
                { label: rightLabel, data: right, borderColor: '#d9822b', backgroundColor: '#d9822b', borderWidth: 1.5, pointRadius: 2, yAxisID: 'y1', tension: 0 }
            ] },
            options: o
        });
    }

    // Gantt chart. Top: arrival markers and one grey "waiting" row per customer that had to wait.
    // Below: one lane per server; coloured block = service (colour by priority), customer number inside,
    // start time above-left and end time below the block. A preempted customer has several blocks.
    // segs  = [[server, start, end, customerId, priority], ...]   waits = [[server, arrival, firstStart, customerId], ...]
    function renderServerGantt(containerId, servers, endTime, segs, waits, byPriority) {
        const host = document.getElementById(containerId);
        if (!host) return;
        host.innerHTML = '';
        const colors = { 1: '#d64545', 2: '#e9a820', 3: '#3aa65b' };
        const waiting = waits.filter(w => w[2] > w[1] + 1e-9).sort((a, b) => a[1] - b[1]);
        const left = 90, right = 30, legendH = 34, arrH = 34, waitRow = 24, laneH = 84, axisH = 44;
        const ppm = Math.max(14, Math.min(60, 1500 / Math.max(endTime, 1)));
        const w = left + endTime * ppm + right;
        const waitTop = legendH + arrH;
        const lanesTop = waitTop + (waiting.length ? waiting.length * waitRow + 28 : 0);
        const h = lanesTop + servers * laneH + axisH;
        const dpr = window.devicePixelRatio || 1;
        const cv = document.createElement('canvas');
        cv.width = w * dpr; cv.height = h * dpr; cv.style.width = w + 'px'; cv.style.height = h + 'px';
        host.appendChild(cv);
        const g = cv.getContext('2d');
        g.scale(dpr, dpr);
        const X = t => left + t * ppm;
        const FONT = 'system-ui, -apple-system, Segoe UI, sans-serif';
        g.fillStyle = '#ffffff'; g.fillRect(0, 0, w, h);

        // time grid
        const steps = [1, 2, 5, 10, 20, 50, 100, 200, 500];
        const step = steps.find(v => v * ppm >= 55) || 500;
        g.strokeStyle = '#e3e8ef'; g.lineWidth = 1;
        for (let t = 0; t <= endTime + 1e-9; t += step) {
            g.beginPath(); g.moveTo(X(t), legendH); g.lineTo(X(t), lanesTop + servers * laneH); g.stroke();
        }

        // legend
        g.textBaseline = 'middle'; g.textAlign = 'left'; g.font = '13px ' + FONT;
        let lx = left;
        const items = byPriority
            ? [['Priority 1 (highest)', colors[1]], ['Priority 2', colors[2]], ['Priority 3', colors[3]], ['Waiting in queue', 'rgba(120,128,140,0.55)']]
            : [['Service', '#2f5fd6'], ['Waiting in queue', 'rgba(120,128,140,0.55)']];
        items.forEach(it => {
            g.fillStyle = it[1]; g.fillRect(lx, 11, 18, 14);
            g.fillStyle = '#1f2937'; g.fillText(it[0], lx + 24, 18);
            lx += 24 + g.measureText(it[0]).width + 26;
        });

        // arrival markers
        g.fillStyle = '#1f2937'; g.font = 'bold 12px ' + FONT; g.textAlign = 'right';
        g.fillText('Arrivals', left - 10, legendH + arrH / 2);
        const arr = {};
        waits.forEach(wt => { arr[wt[3]] = wt[1]; });
        const ids = Object.keys(arr).map(Number).sort((a, b) => arr[a] - arr[b]);
        let lastX = -1e9, level = 0;
        g.textAlign = 'center';
        ids.forEach(id => {
            const x = X(arr[id]);
            level = (x - lastX < 26) ? (level + 1) % 2 : 0;
            lastX = x;
            g.fillStyle = '#1f2937';
            g.beginPath(); g.moveTo(x, legendH + 26); g.lineTo(x - 5, legendH + 17); g.lineTo(x + 5, legendH + 17); g.closePath(); g.fill();
            g.font = '11px ' + FONT;
            g.fillText('P' + id, x, legendH + 8 + level * 0);
        });

        // waiting rows
        if (waiting.length) {
            g.fillStyle = '#1f2937'; g.font = 'bold 12px ' + FONT; g.textAlign = 'right';
            g.fillText('Waiting', left - 10, waitTop + 10);
            waiting.forEach((wt, i) => {
                const y = waitTop + 20 + i * waitRow;
                g.fillStyle = 'rgba(120,128,140,0.55)';
                g.fillRect(X(wt[1]), y, (wt[2] - wt[1]) * ppm, waitRow - 7);
                g.fillStyle = '#1f2937'; g.font = '12px ' + FONT; g.textAlign = 'right';
                g.fillText('P' + wt[3], X(wt[1]) - 6, y + (waitRow - 7) / 2);
                g.textAlign = 'left';
                g.fillText((wt[2] - wt[1]).toFixed(1) + ' min', X(wt[2]) + 6, y + (waitRow - 7) / 2);
            });
        }

        // server lanes
        for (let s = 0; s < servers; s++) {
            const y = lanesTop + s * laneH;
            g.fillStyle = s % 2 ? '#f3f6fa' : '#fafbfd';
            g.fillRect(left, y, endTime * ppm, laneH);
            g.strokeStyle = '#cfd6e0'; g.strokeRect(left, y, endTime * ppm, laneH);
            g.fillStyle = '#1f2937'; g.font = 'bold 14px ' + FONT; g.textAlign = 'right'; g.textBaseline = 'middle';
            g.fillText('Server ' + (s + 1), left - 10, y + laneH / 2);
        }

        // service blocks
        segs.forEach(sg => {
            const y = lanesTop + (sg[0] - 1) * laneH + 20, bh = 38;
            const x0 = X(sg[1]), bw = Math.max((sg[2] - sg[1]) * ppm, 3);
            g.fillStyle = byPriority ? (colors[sg[4]] || '#2f5fd6') : '#2f5fd6';
            g.fillRect(x0, y, bw, bh);
            g.strokeStyle = '#ffffff'; g.lineWidth = 2; g.strokeRect(x0, y, bw, bh);
            g.textBaseline = 'middle'; g.textAlign = 'center';
            if (bw >= 26) {
                g.fillStyle = (byPriority && sg[4] === 2) ? '#1f2937' : '#ffffff';
                g.font = 'bold ' + (bw >= 40 ? 15 : 12) + 'px ' + FONT;
                g.fillText('P' + sg[3], x0 + bw / 2, y + bh / 2);
            }
            // start (above-left) and end (below) times
            g.fillStyle = '#1f2937'; g.font = '11px ' + FONT;
            g.textAlign = 'left'; g.textBaseline = 'bottom';
            g.fillText(fmt(sg[1]), x0 + 1, y - 3);
            g.textAlign = 'right'; g.textBaseline = 'top';
            g.fillText(fmt(sg[2]), x0 + bw - 1, y + bh + 4);
            if (bw < 26) {   // too narrow for a label inside: put it under the block
                g.textAlign = 'center'; g.font = 'bold 11px ' + FONT;
                g.fillText('P' + sg[3], x0 + bw / 2, y + bh + 17);
            }
        });

        // time axis
        const axisY = lanesTop + servers * laneH;
        g.fillStyle = '#1f2937'; g.font = '12px ' + FONT; g.textAlign = 'center'; g.textBaseline = 'top';
        for (let t = 0; t <= endTime + 1e-9; t += step) {
            g.fillText(String(Math.round(t)), X(t), axisY + 8);
        }
        g.textAlign = 'right';
        g.fillText('time (min)', w - right, axisY + 26);
    }
    function fmt(v) { return Math.abs(v - Math.round(v)) < 0.05 ? String(Math.round(v)) : v.toFixed(1); }

    // Positive-only numeric inputs (marked data-positive): block the minus sign and clear a negative value.
    document.addEventListener('keydown', e => {
        const t = e.target;
        if (t && t.matches && t.matches('input[data-positive]') && (e.key === '-' || e.key === '+' || e.key === 'e' || e.key === 'E')) e.preventDefault();
    });
    document.addEventListener('input', e => {
        const t = e.target;
        if (t && t.matches && t.matches('input[data-positive]') && t.value !== '' && parseFloat(t.value) < 0) {
            t.value = t.value.replace('-', '');
            t.dispatchEvent(new Event('input', { bubbles: true }));
        }
    });

    // Saves text as a file (used for the run-history CSV).
    function downloadText(name, text) {
        const url = URL.createObjectURL(new Blob([text], { type: 'text/csv;charset=utf-8' }));
        const a = document.createElement('a');
        a.href = url; a.download = name; document.body.appendChild(a); a.click(); a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    }

    return { downloadText, renderLineChart, renderBarComparison, renderBarChart, renderDualAxis, renderServerGantt, destroy };
})();

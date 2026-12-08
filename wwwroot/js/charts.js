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
            animation: false,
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
        // Downsample large series to keep rendering fast.
        const maxPts = 400;
        let useLabels = labels;
        let useSeries = series;
        if (labels.length > maxPts) {
            const step = Math.ceil(labels.length / maxPts);
            useLabels = labels.filter((_, i) => i % step === 0 || i === labels.length - 1);
            useSeries = series.map(s => ({ ...s, data: s.data.filter((_, i) => i % step === 0 || i === s.data.length - 1) }));
        }
        instances[canvasId] = new Chart(ctx, {
            type: 'line',
            data: {
                labels: useLabels,
                datasets: useSeries.map(s => ({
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

    // Gantt chart. Compact, fast version:
    // - one lane per server; coloured block = service (colour by priority)
    // - light grey bar on the same lane = waiting time before first service
    // - arrival markers shown along the top (staggered)
    // segs  = [[server, start, end, customerId, priority], ...]
    // waits = [[server, arrival, firstStart, customerId], ...]
    function renderServerGantt(containerId, servers, endTime, segs, waits, byPriority) {
        const host = document.getElementById(containerId);
        if (!host) return;
        host.innerHTML = '';
        const colors = { 1: '#d64545', 2: '#e9a820', 3: '#3aa65b' };
        const left = 96, right = 36, legendH = 36, arrH = 44, laneH = 88, axisH = 48;
        // Cap pixel density so very long simulations don't create huge laggy canvases.
        const safeEnd = Math.max(endTime, 1);
        const ppm = Math.max(8, Math.min(60, 1400 / safeEnd));
        const chartW = Math.min(safeEnd * ppm, 6000);
        const scaleX = chartW / safeEnd;
        const w = left + chartW + right;
        const lanesTop = legendH + arrH;
        const h = lanesTop + servers * laneH + axisH;
        const dpr = window.devicePixelRatio || 1;
        const cv = document.createElement('canvas');
        cv.width = w * dpr; cv.height = h * dpr; cv.style.width = w + 'px'; cv.style.height = h + 'px';
        host.appendChild(cv);
        const g = cv.getContext('2d');
        g.scale(dpr, dpr);
        const X = t => left + t * scaleX;
        const FONT = 'system-ui, -apple-system, Segoe UI, sans-serif';
        g.fillStyle = '#ffffff'; g.fillRect(0, 0, w, h);

        // time grid
        const steps = [1, 2, 5, 10, 20, 50, 100, 200, 500, 1000];
        const step = steps.find(v => v * scaleX >= 60) || 1000;
        g.strokeStyle = '#e6eaf0'; g.lineWidth = 1;
        for (let t = 0; t <= safeEnd + 1e-9; t += step) {
            const x = X(t);
            g.beginPath(); g.moveTo(x, legendH); g.lineTo(x, lanesTop + servers * laneH); g.stroke();
        }

        // legend
        g.textBaseline = 'middle'; g.textAlign = 'left'; g.font = '12px ' + FONT;
        let lx = left;
        const items = byPriority
            ? [['Priority 1 (highest)', colors[1]], ['Priority 2', colors[2]], ['Priority 3', colors[3]], ['Waiting (before first service)', 'rgba(120,128,140,0.45)']]
            : [['Service', '#2f5fd6'], ['Waiting (before first service)', 'rgba(120,128,140,0.45)']];
        items.forEach(it => {
            g.fillStyle = it[1]; g.fillRect(lx, 10, 18, 14);
            g.strokeStyle = '#cfd6e0'; g.lineWidth = 0.5; g.strokeRect(lx, 10, 18, 14);
            g.fillStyle = '#1f2937'; g.fillText(it[0], lx + 24, 17);
            lx += 24 + g.measureText(it[0]).width + 28;
        });

        // arrival markers (stagger labels to reduce overlap)
        g.fillStyle = '#1f2937'; g.font = 'bold 12px ' + FONT; g.textAlign = 'right'; g.textBaseline = 'middle';
        g.fillText('Arrivals', left - 10, legendH + 18);
        const arr = {};
        waits.forEach(wt => { arr[wt[3]] = wt[1]; });
        const ids = Object.keys(arr).map(Number).sort((a, b) => arr[a] - arr[b] || a - b);
        let lastX = -1e9, level = 0;
        const maxLabels = 80; // avoid thousands of text draws
        const labelEvery = Math.max(1, Math.ceil(ids.length / maxLabels));
        ids.forEach((id, idx) => {
            const x = X(arr[id]);
            level = (x - lastX < 28) ? (level + 1) % 3 : 0;
            lastX = x;
            g.strokeStyle = '#9ca3af'; g.lineWidth = 1;
            g.beginPath(); g.moveTo(x, legendH + 30); g.lineTo(x, legendH + arrH - 2); g.stroke();
            g.fillStyle = '#374151';
            g.beginPath(); g.moveTo(x, legendH + 34); g.lineTo(x - 4, legendH + 26); g.lineTo(x + 4, legendH + 26); g.closePath(); g.fill();
            if (idx % labelEvery === 0 || ids.length <= maxLabels) {
                g.font = '10px ' + FONT; g.textAlign = 'center'; g.textBaseline = 'bottom';
                g.fillStyle = '#374151';
                g.fillText('P' + id, x, legendH + 26 - level * 9);
            }
        });

        // server lanes
        for (let s = 0; s < servers; s++) {
            const y = lanesTop + s * laneH;
            g.fillStyle = s % 2 ? '#f6f8fb' : '#fbfcfe';
            g.fillRect(left, y, chartW, laneH);
            g.strokeStyle = '#cfd6e0'; g.lineWidth = 1; g.strokeRect(left, y, chartW, laneH);
            g.fillStyle = '#1f2937'; g.font = 'bold 13px ' + FONT; g.textAlign = 'right'; g.textBaseline = 'middle';
            g.fillText('Server ' + (s + 1), left - 10, y + laneH / 2);
        }

        // waiting bars (compact: drawn on the server lane, no extra rows)
        waits.forEach(wt => {
            const start = wt[1], first = wt[2];
            if (first <= start + 1e-9) return;
            const server = wt[0];
            const y = lanesTop + (server - 1) * laneH + 28;
            const bh = 32;
            const x0 = X(start), bw = Math.max((first - start) * scaleX, 1);
            g.fillStyle = 'rgba(120,128,140,0.25)';
            g.fillRect(x0, y, bw, bh);
            g.strokeStyle = 'rgba(120,128,140,0.55)'; g.lineWidth = 0.8; g.strokeRect(x0, y, bw, bh);
        });

        // service blocks
        segs.forEach(sg => {
            const y = lanesTop + (sg[0] - 1) * laneH + 28, bh = 32;
            const x0 = X(sg[1]), bw = Math.max((sg[2] - sg[1]) * scaleX, 2);
            g.fillStyle = byPriority ? (colors[sg[4]] || '#2f5fd6') : '#2f5fd6';
            g.fillRect(x0, y, bw, bh);
            g.strokeStyle = '#ffffff'; g.lineWidth = 1; g.strokeRect(x0, y, bw, bh);

            const name = 'P' + sg[3];
            g.textBaseline = 'middle'; g.textAlign = 'center';
            g.font = 'bold 11px ' + FONT;
            if (bw >= g.measureText(name).width + 8) {
                g.fillStyle = (byPriority && sg[4] === 2) ? '#1f2937' : '#ffffff';
                g.fillText(name, x0 + bw / 2, y + bh / 2);
            } else if (bw >= 10) {
                // tiny block: skip label to reduce clutter
            }

            // start/end times only when block is wide enough to avoid clutter
            if (bw >= 70) {
                g.fillStyle = '#1f2937'; g.font = '10px ' + FONT;
                g.textAlign = 'left'; g.textBaseline = 'top';
                g.fillText(fmt(sg[1]), x0 + 2, y + bh + 2);
                g.textAlign = 'right';
                g.fillText(fmt(sg[2]), x0 + bw - 2, y + bh + 2);
            } else if (bw >= 40) {
                g.fillStyle = '#1f2937'; g.font = '10px ' + FONT;
                g.textAlign = 'center'; g.textBaseline = 'top';
                g.fillText(fmt(sg[2]), x0 + bw / 2, y + bh + 2);
            }
        });

        // time axis
        const axisY = lanesTop + servers * laneH;
        g.strokeStyle = '#9ca3af'; g.lineWidth = 1;
        g.beginPath(); g.moveTo(left, axisY); g.lineTo(left + chartW, axisY); g.stroke();
        g.fillStyle = '#1f2937'; g.font = '11px ' + FONT; g.textAlign = 'center'; g.textBaseline = 'top';
        for (let t = 0; t <= safeEnd + 1e-9; t += step) {
            const x = X(t);
            g.beginPath(); g.moveTo(x, axisY); g.lineTo(x, axisY + 5); g.stroke();
            g.fillText(String(Math.round(t * 100) / 100), x, axisY + 7);
        }
        g.textAlign = 'right';
        g.fillText('time (min)', w - right, axisY + 28);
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

    // Arrivals against simulation time: cumulative number of arrivals (step line, left axis) and the
    // inter-arrival time of each arrival (points, right axis). x = time of the arrival in minutes.
    function renderArrivalsVsTime(canvasId, times, cumulative, gaps) {
        destroy(canvasId);
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        const o = baseOptions('Cumulative arrivals', 'Simulation time (min)');
        o.scales.x = { type: 'linear', beginAtZero: true, title: { display: true, text: 'Simulation time (min)', color: INK },
                       ticks: { color: INK, font: { size: 10 } }, grid: { color: GRID } };
        o.scales.y1 = { position: 'right', beginAtZero: true, title: { display: true, text: 'Inter-arrival time (min)', color: INK },
                        ticks: { color: INK, font: { size: 10 } }, grid: { drawOnChartArea: false } };
        instances[canvasId] = new Chart(ctx, {
            type: 'line',
            data: { datasets: [
                { label: 'Cumulative arrivals', data: times.map((t, i) => ({ x: t, y: cumulative[i] })), borderColor: ACCENT, backgroundColor: ACCENT,
                  borderWidth: 2, pointRadius: 2, stepped: true, tension: 0, yAxisID: 'y' },
                { label: 'Inter-arrival time (min)', data: times.map((t, i) => ({ x: t, y: gaps[i] })), borderColor: '#d9822b', backgroundColor: '#d9822b',
                  showLine: false, pointRadius: 4, yAxisID: 'y1' }
            ] },
            options: o
        });
    }

    return { downloadText, renderLineChart, renderBarComparison, renderBarChart, renderArrivalsVsTime, renderServerGantt, destroy };
})();


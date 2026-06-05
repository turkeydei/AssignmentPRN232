// ─── Config ────────────────────────────────────────────────────
const API_URL = '/odata/CountryStats';
let allData       = [];
let mapMetric     = 'Confirmed';
let treemapMetric = 'Confirmed';

// ─── Helpers ───────────────────────────────────────────────────
function getMetricValue(item, metric) {
    switch (metric) {
        case 'Confirmed':    return item.Confirmed     ?? 0;
        case 'Active':       return item.Active        ?? 0;
        case 'Recovered':    return item.Recovered     ?? 0;
        case 'Deaths':       return item.Deaths        ?? 0;
        case 'DailyIncrease':return item.DailyConfirmed ?? 0;
        default:             return 0;
    }
}

function metricLabel(metric) {
    const m = { Confirmed:'Confirmed', Active:'Active', Recovered:'Recovered',
                Deaths:'Deaths', DailyIncrease:'Daily Increase' };
    return m[metric] || metric;
}

function formatNumber(n) {
    return (n ?? 0).toLocaleString('en-US');
}

// ─── Colorscale for map (blue tones like assignment) ───────────
const mapColorscale = {
    Confirmed:    [[0,'#deebf7'],[0.2,'#9ecae1'],[0.5,'#4292c6'],[0.8,'#2171b5'],[1,'#084594']],
    Active:       [[0,'#fff5eb'],[0.2,'#fdd0a2'],[0.5,'#fd8d3c'],[0.8,'#d94801'],[1,'#7f2704']],
    Recovered:    [[0,'#e5f5e0'],[0.2,'#a1d99b'],[0.5,'#41ab5d'],[0.8,'#238b45'],[1,'#00441b']],
    Deaths:       [[0,'#f2f0f7'],[0.2,'#cbc9e2'],[0.5,'#9e9ac8'],[0.8,'#756bb1'],[1,'#54278f']],
    DailyIncrease:[[0,'#fee5d9'],[0.2,'#fcae91'],[0.5,'#fb6a4a'],[0.8,'#de2d26'],[1,'#a50f15']],
};

// Bright multicolor palette for treemap (giống đề – nhiều màu sắc)
const TREEMAP_COLORS = [
    '#e63946','#457b9d','#2a9d8f','#e9c46a','#f4a261',
    '#264653','#8338ec','#fb5607','#3a86ff','#06d6a0',
    '#d62828','#023e8a','#40916c','#f77f00','#7209b7',
    '#b5179e','#0077b6','#52b788','#e07a5f','#3d405b',
    '#81b29a','#f2cc8f','#118ab2','#06d6a0','#ef476f',
    '#ffd166','#06aed5','#086788','#ff6b6b','#4ecdc4',
];

// ─── Load Data ─────────────────────────────────────────────────
async function loadData() {
    try {
        const res  = await fetch(`${API_URL}?$orderby=Confirmed desc&$top=200`);
        const json = await res.json();
        allData    = json.value || [];
        renderMap();
        renderTreemap();
    } catch (err) {
        console.error('Data load error:', err);
    }
}

// ─── World Map (Plotly choropleth) ─────────────────────────────
function renderMap() {
    const mapData = allData.filter(d => d.Iso3 && d.Iso3 !== 'XXX');
    const values  = mapData.map(d => getMetricValue(d, mapMetric));

    const trace = {
        type: 'choropleth',
        locationmode: 'ISO-3',
        locations: mapData.map(d => d.Iso3),
        z: values,
        text: mapData.map(d => d.CountryName),
        colorscale: mapColorscale[mapMetric] || mapColorscale.Confirmed,
        showscale: true,
        colorbar: {
            title: { text: metricLabel(mapMetric), font: { size: 11, color: '#4a5568' } },
            tickfont: { size: 10, color: '#718096' },
            thickness: 14,
            len: 0.75,
            bgcolor: 'rgba(0,0,0,0)',
            bordercolor: '#e2e8f0'
        },
        hovertemplate: '<b>%{text}</b><br>' + metricLabel(mapMetric) + ': %{z:,}<extra></extra>'
    };

    const layout = {
        geo: {
            showframe: false,
            showcoastlines: true,
            coastlinecolor: '#a0aec0',
            showland: true,
            landcolor: '#edf2f7',
            showocean: true,
            oceancolor: '#ebf8ff',
            showcountries: true,
            countrycolor: '#cbd5e0',
            projection: { type: 'natural earth' },
            bgcolor: 'white'
        },
        margin: { l: 0, r: 0, t: 4, b: 0 },
        paper_bgcolor: 'white',
        plot_bgcolor:  'white',
    };

    Plotly.react('worldMap', [trace], layout, { responsive: true, displayModeBar: false });
}

// ─── Treemap (D3 – tất cả các nước, multicolor) ───────────────
function renderTreemap() {
    const container = document.getElementById('treemap');
    container.innerHTML = '';

    const metric = treemapMetric;

    // Giữ TẤT CẢ các nước có dữ liệu
    const data = allData
        .map(d => ({ name: d.CountryName, value: getMetricValue(d, metric) }))
        .filter(d => d.value > 0)
        .sort((a, b) => b.value - a.value);

    const grandTotal = data.reduce((s, d) => s + d.value, 0);
    if (grandTotal === 0) return;

    const total = grandTotal;

    const width  = container.clientWidth  || 900;
    const height = container.clientHeight || 500;

    const root = d3.hierarchy({ children: data }).sum(d => d.value);
    d3.treemap().size([width, height]).paddingInner(2).paddingOuter(0)(root);

    root.leaves().forEach((node, i) => {
        const pctRaw = (node.data.value / grandTotal) * 100;
        const pct    = pctRaw >= 1   ? Math.round(pctRaw) + '%'
                     : pctRaw >= 0.1 ? pctRaw.toFixed(1) + '%'
                     : '<1%';

        const w = node.x1 - node.x0;
        const h = node.y1 - node.y0;

        const cell = document.createElement('div');
        cell.className = 'treemap-cell';
        cell.style.left       = node.x0 + 'px';
        cell.style.top        = node.y0 + 'px';
        cell.style.width      = w + 'px';
        cell.style.height     = h + 'px';
        cell.style.background = TREEMAP_COLORS[i % TREEMAP_COLORS.length];
        cell.title = `${node.data.name}: ${formatNumber(node.data.value)} (${pct})`;

        // Font size tự co theo kích thước ô
        const fs   = Math.min(Math.max(Math.floor(Math.min(w / 7, h / 3.5)), 7), 13);
        const fsLg = fs;
        const fsSm = Math.max(fs - 1, 6);
        const fsXs = Math.max(fs - 2, 6);

        // Rút gọn tên vừa ô
        const maxChars  = Math.floor(w / (fsLg * 0.58));
        const shortName = node.data.name.length > maxChars
            ? node.data.name.substring(0, Math.max(maxChars - 1, 2)) + '…'
            : node.data.name;

        if (w > 65 && h > 50) {
            // Ô lớn: Tên + số ca + %
            cell.innerHTML = `
                <div class="country-name"  style="font-size:${fsLg}px">${shortName}</div>
                <div class="country-value" style="font-size:${fsSm}px">${formatNumber(node.data.value)}</div>
                <div class="country-pct"   style="font-size:${fsXs}px">${pct}</div>`;
        } else if (w > 38 && h > 30) {
            // Ô vừa: Tên + %
            cell.innerHTML = `
                <div class="country-name" style="font-size:${fsLg}px">${shortName}</div>
                <div class="country-pct"  style="font-size:${fsXs}px">${pct}</div>`;
        } else {
            // Ô nhỏ: luôn hiện % (dù rất nhỏ)
            cell.innerHTML = `<div class="country-pct" style="font-size:${fsXs}px;line-height:1">${pct}</div>`;
        }

        container.appendChild(cell);
    });
}

// ─── Filter buttons ────────────────────────────────────────────
function setupFilters(containerId, callback) {
    const container = document.getElementById(containerId);
    if (!container) return;
    container.querySelectorAll('.filter-btn').forEach(btn => {
        btn.addEventListener('click', () => {
            container.querySelectorAll('.filter-btn').forEach(b => b.classList.remove('active'));
            btn.classList.add('active');
            callback(btn.dataset.metric);
        });
    });
}

setupFilters('mapFilters', metric => {
    mapMetric = metric;
    renderMap();
});

setupFilters('treemapFilters', metric => {
    treemapMetric = metric;
    renderTreemap();
});

window.addEventListener('resize', () => {
    if (allData.length) renderTreemap();
});

// ─── Boot ──────────────────────────────────────────────────────
loadData();

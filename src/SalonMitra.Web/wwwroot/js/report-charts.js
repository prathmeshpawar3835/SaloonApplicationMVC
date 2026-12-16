// Draws the report chart from the rows already on the page; line, area, bar and doughnut share the same data.
(() => {
  const canvas = document.querySelector('canvas[data-report-chart]');
  if (!canvas || !window.Chart) return;
  const data = JSON.parse(canvas.dataset.reportChart);
  const css = n => getComputedStyle(document.documentElement).getPropertyValue(n).trim();
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const palette = () => [css('--brand'), css('--secondary'), css('--accent'), '#5B7CD6', '#C9507A', '#B7791F', '#7A4FC0', '#16836B', '#E08A5B', '#4F9DA6', '#9AA0AE', '#D4AF77'];
  let type = document.querySelector('[data-chart-type][aria-pressed="true"]')?.dataset.chartType ?? 'bar';
  let index = 0, chart;
  const fmt = (v, money) => (money ? data.symbol : '') + Number(v).toLocaleString(undefined, { maximumFractionDigits: 2 });
  function build() {
    const s = data.series[index], colors = palette();
    const circle = type === 'doughnut';
    chart?.destroy();
    const tint = c => c + '33';
    chart = new Chart(canvas, {
      type: type === 'area' ? 'line' : type,
      data: { labels: data.labels, datasets: [{
        label: s.name, data: s.values,
        backgroundColor: circle ? colors : type === 'area' ? tint(colors[0].length === 7 ? colors[0] : '#A78BFA') : colors[0],
        borderColor: circle ? css('--surface') : colors[0], borderWidth: circle ? 2 : type === 'bar' ? 0 : 2.5,
        borderRadius: type === 'bar' ? 8 : 0, fill: type === 'area', tension: .35, pointRadius: data.labels.length > 40 ? 0 : 3, pointHoverRadius: 6, hoverOffset: circle ? 8 : 0
      }] },
      options: {
        responsive: true, maintainAspectRatio: false, interaction: { mode: circle ? 'nearest' : 'index', intersect: false },
        animation: reduced ? false : { duration: 240, easing: 'easeOutQuart' },
        plugins: {
          legend: { display: circle, position: 'bottom', labels: { color: css('--ink'), boxWidth: 12, usePointStyle: true } },
          tooltip: { backgroundColor: css('--side'), titleColor: '#fff', bodyColor: '#fff', padding: 10, cornerRadius: 10, displayColors: circle, callbacks: { label: c => ' ' + (circle ? c.label + ': ' : '') + fmt(c.parsed.y ?? c.parsed, s.money) } }
        },
        scales: circle ? {} : {
          x: { grid: { display: false }, ticks: { color: css('--muted'), maxRotation: 0, autoSkip: true, maxTicksLimit: 12 } },
          y: { beginAtZero: true, grid: { color: css('--line') }, border: { display: false }, ticks: { color: css('--muted'), callback: v => fmt(v, s.money) } }
        }
      }
    });
    canvas.parentElement.classList.remove('loading');
  }
  document.querySelectorAll('[data-chart-type]').forEach(b => b.addEventListener('click', () => {
    type = b.dataset.chartType;
    document.querySelectorAll('[data-chart-type]').forEach(x => x.setAttribute('aria-pressed', x === b ? 'true' : 'false'));
    build();
  }));
  document.querySelector('[data-chart-series]')?.addEventListener('change', e => { index = +e.target.value; build(); });
  build();
})();

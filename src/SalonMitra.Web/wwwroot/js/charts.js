// Draws every <canvas data-chart> from its data- attributes.
const css = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
for (const canvas of document.querySelectorAll('canvas[data-chart]')) {
    const type = canvas.dataset.chart;
    const palette = [css('--brand'), css('--accent'), '#5B7CD6', '#C9507A', '#7A4FC0', '#B7791F'];
    new window.Chart(canvas, {
        type,
        data: {
            labels: JSON.parse(canvas.dataset.labels),
            datasets: [{
                data: JSON.parse(canvas.dataset.values),
                backgroundColor: type === 'doughnut' ? palette : css('--brand'),
                borderColor: type === 'line' ? css('--brand') : 'transparent',
                borderWidth: type === 'line' ? 3 : 0,
                borderRadius: type === 'bar' ? 6 : 0,
                tension: .35, pointRadius: 3
            }]
        },
        options: {
            responsive: true, maintainAspectRatio: false, animation: matchMedia('(prefers-reduced-motion: reduce)').matches ? false : { duration: 240, easing: 'easeOutQuart' },
            plugins: { tooltip: { backgroundColor: css('--side'), padding: 10, cornerRadius: 10 }, legend: { display: type === 'doughnut', position: 'bottom', labels: { color: css('--ink'), boxWidth: 12 } } },
            scales: type === 'doughnut' ? {} : {
                x: { grid: { display: false }, ticks: { color: css('--muted'), maxRotation: 0, autoSkip: true } },
                y: { beginAtZero: true, grid: { color: css('--line') }, ticks: { color: css('--muted'), precision: 0 } }
            }
        }
    });
}

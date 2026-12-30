import {
  BarElement,
  CategoryScale,
  Chart,
  ChartOptions,
  LinearScale,
  Plugin,
  Tooltip,
  TooltipItem,
} from 'chart.js';
import React, { useMemo } from 'react';
import { Bar } from 'react-chartjs-2';
import useChartColors from 'Statistics/useChartColors';
import { BarChartItem } from './BarChart';
import { getChartAriaLabel } from './ChartContainer';
import styles from './HorizontalBarChart.module.css';

Chart.register(BarElement, CategoryScale, LinearScale, Tooltip);

const MIN_CHART_HEIGHT = 300;
const ROW_HEIGHT = 30;
const AXIS_HEIGHT = 48;
const NARROW_WIDTH_BREAKPOINT = 460;
const MAX_NARROW_LABEL_LENGTH = 18;

const valueLabelsPlugin: Plugin<'bar'> = {
  id: 'horizontalBarValueLabels',
  afterDatasetsDraw: (chart) => {
    const dataset = chart.data.datasets[0];
    const meta = chart.getDatasetMeta(0);

    if (!dataset || !meta?.data?.length) {
      return;
    }

    const { ctx } = chart;
    const textColor = chart.options.color;
    const fontFamily = Chart.defaults.font.family || 'sans-serif';
    const fontSize = Chart.defaults.font.size || 12;

    ctx.save();
    ctx.fillStyle = typeof textColor === 'string' ? textColor : '#fff';
    ctx.font = `${fontSize}px ${fontFamily}`;
    ctx.textAlign = 'left';
    ctx.textBaseline = 'middle';

    meta.data.forEach((barElement, index) => {
      const rawValue = dataset.data[index];

      if (typeof rawValue !== 'number') {
        return;
      }

      ctx.fillText(rawValue.toLocaleString(), barElement.x + 6, barElement.y);
    });

    ctx.restore();
  },
};

const CHART_PLUGINS: Plugin<'bar'>[] = [valueLabelsPlugin];

interface HorizontalBarChartProps {
  title: string;
  items: BarChartItem[];
}

function HorizontalBarChart({ title, items }: HorizontalBarChartProps) {
  const colors = useChartColors();

  const sortedItems = useMemo(() => {
    return [...items].sort((a, b) => b.value - a.value);
  }, [items]);

  const chartHeight = useMemo(() => {
    return Math.max(
      MIN_CHART_HEIGHT,
      sortedItems.length * ROW_HEIGHT + AXIS_HEIGHT
    );
  }, [sortedItems.length]);

  const rightPadding = useMemo(() => {
    const maxValueLength = sortedItems.reduce((max, item) => {
      return Math.max(max, item.value.toLocaleString().length);
    }, 1);

    return Math.max(36, maxValueLength * 8 + 14);
  }, [sortedItems]);

  const data = useMemo(() => {
    return {
      labels: sortedItems.map((item) => item.label),
      datasets: [
        {
          data: sortedItems.map((item) => item.value),
          backgroundColor: colors.bar,
          borderRadius: 3,
          maxBarThickness: 24,
        },
      ],
    };
  }, [colors, sortedItems]);

  const options = useMemo<ChartOptions<'bar'>>(() => {
    return {
      indexAxis: 'y',
      responsive: true,
      maintainAspectRatio: false,
      color: colors.text,
      layout: {
        padding: {
          right: rightPadding,
        },
      },
      interaction: {
        mode: 'index',
        axis: 'y',
        intersect: false,
      },
      scales: {
        x: {
          beginAtZero: true,
          ticks: {
            precision: 0,
            maxTicksLimit: 6,
            color: colors.text,
          },
          grid: {
            color: colors.grid,
          },
        },
        y: {
          ticks: {
            autoSkip: false,
            color: colors.text,
            callback(value) {
              const label = this.getLabelForValue(Number(value));

              if (
                this.chart.width < NARROW_WIDTH_BREAKPOINT &&
                label.length > MAX_NARROW_LABEL_LENGTH
              ) {
                return `${label
                  .slice(0, MAX_NARROW_LABEL_LENGTH - 1)
                  .trimEnd()}…`;
              }

              return label;
            },
          },
          grid: {
            display: false,
          },
        },
      },
      plugins: {
        legend: {
          display: false,
        },
        tooltip: {
          callbacks: {
            label: (context: TooltipItem<'bar'>) => {
              return ` ${(context.parsed.x ?? 0).toLocaleString()}`;
            },
            afterBody: (contexts: TooltipItem<'bar'>[]) => {
              const index = contexts[0]?.dataIndex ?? 0;

              return sortedItems[index]?.tooltipLines ?? [];
            },
          },
        },
      },
    };
  }, [colors, rightPadding, sortedItems]);

  return (
    <div className={styles.container}>
      <div className={styles.title}>{title}</div>

      <div className={styles.chart} style={{ height: chartHeight }}>
        <Bar
          data={data}
          options={options}
          plugins={CHART_PLUGINS}
          aria-label={getChartAriaLabel(title, sortedItems)}
        />
      </div>
    </div>
  );
}

export default HorizontalBarChart;

import React, { useMemo } from 'react';
import formatPercent from 'Utilities/Number/formatPercent';
import translate from 'Utilities/String/translate';
import DoughnutChart from './Charts/DoughnutChart';
import useChartColors, { ChartColors } from './useChartColors';
import {
  DownloadStatusStatistics,
  EpisodeDownloadStatus,
} from './useStatistics';
import styles from './DownloadStatusBreakdown.module.css';

interface StatusDetails {
  label: string;
  description: string;
  color: string;
}

const getStatusDetails = (
  colors: ChartColors
): Record<EpisodeDownloadStatus, StatusDetails> => ({
  downloaded: {
    label: translate('Downloaded'),
    description: translate('StatisticsDownloadStatusDownloadedHelpText'),
    color: colors.successColor,
  },
  downloadedBelowCutoff: {
    label: translate('StatisticsDownloadStatusBelowCutoff'),
    description: translate('StatisticsDownloadStatusBelowCutoffHelpText'),
    color: colors.palette[8],
  },
  downloading: {
    label: translate('Downloading'),
    description: translate('StatisticsDownloadStatusDownloadingHelpText'),
    color: colors.palette[4],
  },
  queued: {
    label: translate('StatisticsDownloadStatusQueued'),
    description: translate('StatisticsDownloadStatusQueuedHelpText'),
    color: colors.palette[9],
  },
  waitingToImport: {
    label: translate('WaitingToImport'),
    description: translate('StatisticsDownloadStatusWaitingToImportHelpText'),
    color: colors.bar,
  },
  importBlocked: {
    label: translate('StatisticsDownloadStatusImportBlocked'),
    description: translate('StatisticsDownloadStatusImportBlockedHelpText'),
    color: colors.warningColor,
  },
  failedOrWarning: {
    label: translate('StatisticsDownloadStatusFailedOrWarning'),
    description: translate('StatisticsDownloadStatusFailedOrWarningHelpText'),
    color: colors.palette[5],
  },
  missing: {
    label: translate('Missing'),
    description: translate('StatisticsDownloadStatusMissingHelpText'),
    color: colors.dangerColor,
  },
  unmonitored: {
    label: translate('Unmonitored'),
    description: translate('StatisticsDownloadStatusUnmonitoredHelpText'),
    color: colors.grayColor,
  },
  notAired: {
    label: translate('StatisticsDownloadStatusNotAired'),
    description: translate('StatisticsDownloadStatusNotAiredHelpText'),
    color: colors.palette[6],
  },
});

interface DownloadStatusBreakdownProps {
  items: DownloadStatusStatistics[];
}

function DownloadStatusBreakdown({ items }: DownloadStatusBreakdownProps) {
  const colors = useChartColors();

  const rows = useMemo(() => {
    const details = getStatusDetails(colors);

    return items.map(({ status, episodeCount }) => ({
      ...details[status],
      status,
      value: episodeCount,
    }));
  }, [colors, items]);

  const chartItems = useMemo(() => rows.filter((row) => row.value > 0), [rows]);
  const total = rows.reduce((acc, row) => acc + row.value, 0);
  const title = translate('StatisticsDownloadStatus');

  if (!total) {
    return (
      <div className={styles.empty}>
        <div className={styles.title}>{title}</div>
        {translate('StatisticsDownloadStatusEmpty')}
      </div>
    );
  }

  return (
    <div className={styles.breakdown}>
      <DoughnutChart title={title} items={chartItems} />

      <div className={styles.details}>
        <table className={styles.table} aria-label={title}>
          <thead>
            <tr>
              <th scope="col">{translate('Status')}</th>
              <th scope="col" className={styles.number}>
                {translate('Episodes')}
              </th>
              <th scope="col" className={styles.number}>
                %
              </th>
            </tr>
          </thead>

          <tbody>
            {rows.map((row) => (
              <tr
                key={row.status}
                className={row.value ? undefined : styles.zero}
              >
                <th scope="row">
                  <span
                    className={styles.swatch}
                    style={{ backgroundColor: row.color }}
                  />
                  <span className={styles.label}>{row.label}</span>
                  <span className={styles.description}>{row.description}</span>
                </th>
                <td className={styles.number}>{row.value.toLocaleString()}</td>
                <td className={styles.number}>
                  {formatPercent(row.value, total, 1)}
                </td>
              </tr>
            ))}
          </tbody>

          <tfoot>
            <tr>
              <th scope="row">{translate('TotalEpisodes')}</th>
              <td className={styles.number}>{total.toLocaleString()}</td>
              <td className={styles.number}>100%</td>
            </tr>
          </tfoot>
        </table>

        <div className={styles.note}>
          {translate('StatisticsDownloadStatusNote')}
        </div>
      </div>
    </div>
  );
}

export default DownloadStatusBreakdown;

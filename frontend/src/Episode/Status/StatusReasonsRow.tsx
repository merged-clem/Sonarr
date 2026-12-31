import React, { ReactNode } from 'react';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import DownloadStatus from './DownloadStatus';
import { QueueItemStatus } from './getQueueItemStatus';
import StatusReasons, {
  PackReference,
  StatusReasonItem,
} from './StatusReasons';
import styles from './StatusReasonsRow.module.css';

interface StatusReasonsRowProps {
  reasons: StatusReasonItem[];
  columns: Column[];
  hasSelectColumn?: boolean;
  packReference?: PackReference;
  collapsedCount?: number;
  // The status in the row above, repeated where small screens scroll it out of view
  queueStatus?: QueueItemStatus;
  // Repeated there instead, when the pill has more to show than the queue status
  statusPill?: ReactNode;
}

// Full width row below another one, reasons are too long for the status column
function StatusReasonsRow({
  reasons,
  columns,
  hasSelectColumn = false,
  packReference,
  collapsedCount,
  queueStatus,
  statusPill = queueStatus ? <DownloadStatus status={queueStatus} /> : null,
}: StatusReasonsRowProps) {
  // Without the status column the reasons are the only thing left to say it
  const hasStatusColumn = columns.some(
    (column) => column.name === 'status' && column.isVisible
  );
  const shownReasons = hasStatusColumn
    ? reasons.filter((reason) => !reason.isInStatus)
    : reasons;

  if (!shownReasons.length && !statusPill) {
    return null;
  }

  const columnCount =
    columns.filter((column) => column.isVisible).length +
    (hasSelectColumn ? 1 : 0);

  return (
    <TableRow
      className={shownReasons.length ? undefined : styles.smallScreenOnly}
    >
      <td className={styles.cell} colSpan={columnCount}>
        {statusPill ? <div className={styles.status}>{statusPill}</div> : null}

        {shownReasons.length ? (
          <StatusReasons
            className={styles.reasons}
            reasons={shownReasons}
            packReference={packReference}
            collapsedCount={collapsedCount}
          />
        ) : null}
      </td>
    </TableRow>
  );
}

export default StatusReasonsRow;

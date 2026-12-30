import React from 'react';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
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
}

// Full width row below another one, reasons are too long for the status column
function StatusReasonsRow({
  reasons,
  columns,
  hasSelectColumn = false,
  packReference,
  collapsedCount,
}: StatusReasonsRowProps) {
  if (!reasons.length) {
    return null;
  }

  const columnCount =
    columns.filter((column) => column.isVisible).length +
    (hasSelectColumn ? 1 : 0);

  return (
    <TableRow>
      <td className={styles.cell} colSpan={columnCount}>
        <StatusReasons
          className={styles.reasons}
          reasons={reasons}
          packReference={packReference}
          collapsedCount={collapsedCount}
        />
      </td>
    </TableRow>
  );
}

export default StatusReasonsRow;

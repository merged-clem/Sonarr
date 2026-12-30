import React from 'react';
import Label from 'Components/Label';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import { StatusKind } from 'Episode/Status/episodeDisplayStatus';
import styles from './QueueStatusCell.module.css';

interface QueueStatusCellProps {
  label: string;
  kind: StatusKind;
}

function QueueStatusCell({ label, kind }: QueueStatusCellProps) {
  return (
    <TableRowCell className={styles.status}>
      <Label kind={kind}>{label}</Label>
    </TableRowCell>
  );
}

export default QueueStatusCell;

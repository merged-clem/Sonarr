import React, { useCallback } from 'react';
import ProtocolLabel from 'Activity/Queue/ProtocolLabel';
import { useSelect } from 'App/Select/SelectContext';
import Label from 'Components/Label';
import SeriesTagList from 'Components/SeriesTagList';
import TableRowCell from 'Components/Table/Cells/TableRowCell';
import TableSelectCell from 'Components/Table/Cells/TableSelectCell';
import Column from 'Components/Table/Column';
import TableRow from 'Components/Table/TableRow';
import DownloadProtocol from 'DownloadClient/DownloadProtocol';
import { kinds } from 'Helpers/Props';
import { getFailDownloads } from 'Settings/Indexers/failDownloads';
import { IndexerModel } from 'Settings/Indexers/useIndexers';
import { SelectStateInputProps } from 'typings/props';
import translate from 'Utilities/String/translate';
import IndexerTestResult from '../../Testing/IndexerTestResult';
import { IndexerTestOutcome } from '../../Testing/indexerTestStore';
import FailDownloadsLabels from '../FailDownloadsLabels';
import styles from './ManageIndexersModalRow.module.css';

interface ManageIndexersModalRowProps {
  id: number;
  name: string;
  protocol: DownloadProtocol;
  enableRss: boolean;
  enableAutomaticSearch: boolean;
  enableInteractiveSearch: boolean;
  priority: number;
  seasonSearchMaximumSingleEpisodeAge: number;
  implementation: string;
  tags: number[];
  columns: Column[];
  indexer: IndexerModel;
  lastResult?: IndexerTestOutcome;
}

function ManageIndexersModalRow(props: ManageIndexersModalRowProps) {
  const {
    id,
    name,
    protocol,
    enableRss,
    enableAutomaticSearch,
    enableInteractiveSearch,
    priority,
    seasonSearchMaximumSingleEpisodeAge,
    implementation,
    tags,
    indexer,
    lastResult,
  } = props;

  const { toggleSelected, useIsSelected } = useSelect<IndexerModel>();
  const isSelected = useIsSelected(id);

  const onSelectedChangeWrapper = useCallback(
    ({ id, value, shiftKey }: SelectStateInputProps) => {
      toggleSelected({
        id,
        isSelected: value,
        shiftKey,
      });
    },
    [toggleSelected]
  );

  return (
    <TableRow>
      <TableSelectCell
        id={id}
        isSelected={isSelected}
        onSelectedChange={onSelectedChangeWrapper}
      />

      <TableRowCell className={styles.name}>{name}</TableRowCell>

      <TableRowCell className={styles.protocol}>
        <ProtocolLabel protocol={protocol} />
      </TableRowCell>

      <TableRowCell className={styles.implementation}>
        {implementation}
      </TableRowCell>

      <TableRowCell className={styles.enableRss}>
        <Label
          kind={enableRss ? kinds.SUCCESS : kinds.DISABLED}
          outline={!enableRss}
        >
          {enableRss ? translate('Yes') : translate('No')}
        </Label>
      </TableRowCell>

      <TableRowCell className={styles.enableAutomaticSearch}>
        <Label
          kind={enableAutomaticSearch ? kinds.SUCCESS : kinds.DISABLED}
          outline={!enableAutomaticSearch}
        >
          {enableAutomaticSearch ? translate('Yes') : translate('No')}
        </Label>
      </TableRowCell>

      <TableRowCell className={styles.enableInteractiveSearch}>
        <Label
          kind={enableInteractiveSearch ? kinds.SUCCESS : kinds.DISABLED}
          outline={!enableInteractiveSearch}
        >
          {enableInteractiveSearch ? translate('Yes') : translate('No')}
        </Label>
      </TableRowCell>

      <TableRowCell className={styles.priority}>{priority}</TableRowCell>

      <TableRowCell className={styles.seasonSearchMaximumSingleEpisodeAge}>
        {seasonSearchMaximumSingleEpisodeAge}
      </TableRowCell>

      <TableRowCell className={styles.tags}>
        <SeriesTagList tags={tags} />
      </TableRowCell>

      <TableRowCell>
        <IndexerTestResult
          indexerId={id}
          result={lastResult}
          isCompact={true}
        />
      </TableRowCell>

      <TableRowCell>
        <FailDownloadsLabels values={getFailDownloads(indexer)} />
      </TableRowCell>
    </TableRow>
  );
}

export default ManageIndexersModalRow;

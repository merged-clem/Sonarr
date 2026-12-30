import React, { useCallback } from 'react';
import { SetFilter } from 'Components/Filter/Filter';
import FilterModal, { FilterModalProps } from 'Components/Filter/FilterModal';
import { setQueueOption } from './queueOptionsStore';
import { useQueueFilterOption, useQueueStatusGroup } from './queueStatusGroups';
import useQueue, { FILTER_BUILDER } from './useQueue';

type QueueFilterModalProps = FilterModalProps<History>;

export default function QueueFilterModal(props: QueueFilterModalProps) {
  const { records } = useQueue();
  const { optionName } = useQueueFilterOption(!!useQueueStatusGroup());

  const dispatchSetFilter = useCallback(
    ({ selectedFilterKey }: SetFilter) => {
      setQueueOption(optionName, selectedFilterKey);
    },
    [optionName]
  );

  return (
    <FilterModal
      {...props}
      sectionItems={records}
      filterBuilderProps={FILTER_BUILDER}
      customFilterType="queue"
      dispatchSetFilter={dispatchSetFilter}
    />
  );
}

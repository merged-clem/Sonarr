import React, { useCallback, useState } from 'react';
import Button from 'Components/Link/Button';
import { kinds, sizes } from 'Helpers/Props';
import { Kind } from 'Helpers/Props/kinds';
import InteractiveImportModal from 'InteractiveImport/InteractiveImportModal';
import { downloadMatchImportOptionsStore } from 'InteractiveImport/interactiveImportOptionsStore';
import translate from 'Utilities/String/translate';
import { useDownloadMatchStatus } from './useDownloadMatch';

interface ReviewDownloadMatchesButtonProps {
  // Everything that was found when not set
  episodeIds?: number[];
  kind?: Extract<Kind, 'default' | 'primary'>;
  children: string;
}

// For where the modal has to outlive what opens it
export function useReviewDownloadMatches(episodeIds?: number[]) {
  const { data } = useDownloadMatchStatus();
  const [isOpen, setIsOpen] = useState(false);

  const handlePress = useCallback(() => {
    // Always start with the mode that leaves the download alone, whatever was used last time
    downloadMatchImportOptionsStore.setOption('importMode', 'copy');
    setIsOpen(true);
  }, []);

  const handleModalClose = useCallback(() => setIsOpen(false), []);

  const modal = (
    <InteractiveImportModal
      isOpen={isOpen}
      isDownloadMatches={true}
      episodeIds={episodeIds}
      optionsStore={downloadMatchImportOptionsStore}
      modalTitle={translate('DownloadMatchImportTitle')}
      title={data?.scan?.downloadsFolder ?? ''}
      onModalClose={handleModalClose}
    />
  );

  return { openReview: handlePress, isReviewOpen: isOpen, modal };
}

function ReviewDownloadMatchesButton({
  episodeIds,
  kind = kinds.DEFAULT,
  children,
}: ReviewDownloadMatchesButtonProps) {
  const { openReview, modal } = useReviewDownloadMatches(episodeIds);

  return (
    <>
      <Button kind={kind} size={sizes.SMALL} onPress={openReview}>
        {children}
      </Button>

      {modal}
    </>
  );
}

export default ReviewDownloadMatchesButton;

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

function ReviewDownloadMatchesButton({
  episodeIds,
  kind = kinds.DEFAULT,
  children,
}: ReviewDownloadMatchesButtonProps) {
  const { data } = useDownloadMatchStatus();
  const [isOpen, setIsOpen] = useState(false);

  const handlePress = useCallback(() => {
    // Always start with the mode that leaves the download alone, whatever was used last time
    downloadMatchImportOptionsStore.setOption('importMode', 'copy');
    setIsOpen(true);
  }, []);

  const handleModalClose = useCallback(() => setIsOpen(false), []);

  return (
    <>
      <Button kind={kind} size={sizes.SMALL} onPress={handlePress}>
        {children}
      </Button>

      <InteractiveImportModal
        isOpen={isOpen}
        isDownloadMatches={true}
        episodeIds={episodeIds}
        optionsStore={downloadMatchImportOptionsStore}
        modalTitle={translate('DownloadMatchImportTitle')}
        title={data?.scan?.downloadsFolder ?? ''}
        onModalClose={handleModalClose}
      />
    </>
  );
}

export default ReviewDownloadMatchesButton;

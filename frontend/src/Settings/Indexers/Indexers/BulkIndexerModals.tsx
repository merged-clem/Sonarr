import React, { useCallback } from 'react';
import ConfirmModal from 'Components/Modal/ConfirmModal';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import { IndexerModel } from '../useIndexers';
import styles from './BulkIndexerModals.module.css';

interface DisableIndexersModalProps {
  isOpen: boolean;
  indexers: IndexerModel[];
  onSave: (payload: object) => void;
  onModalClose: () => void;
}

export function DisableIndexersModal({
  isOpen,
  indexers,
  onSave,
  onModalClose,
}: DisableIndexersModalProps) {
  const handleConfirm = useCallback(() => {
    onSave({
      enableRss: false,
      enableAutomaticSearch: false,
      enableInteractiveSearch: false,
    });
    onModalClose();
  }, [onSave, onModalClose]);

  // Prowlarr names what it adds this way
  const hasProwlarrIndexers = indexers.some((indexer) =>
    indexer.name.endsWith('(Prowlarr)')
  );

  return (
    <ConfirmModal
      isOpen={isOpen}
      kind={kinds.DANGER}
      title={translate('DisableIndexers')}
      message={
        <>
          <div>
            {translate('DisableIndexersMessage', { count: indexers.length })}
          </div>

          <ul className={styles.names}>
            {indexers.map((indexer) => (
              <li key={indexer.id}>{indexer.name}</li>
            ))}
          </ul>

          {hasProwlarrIndexers ? (
            <div>{translate('DisableIndexersProwlarrWarning')}</div>
          ) : null}
        </>
      }
      confirmLabel={translate('DisableIndexers')}
      onConfirm={handleConfirm}
      onCancel={onModalClose}
    />
  );
}

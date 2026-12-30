import { NewCommandBody } from 'Commands/Command';
import { PropertyFilter } from 'Filters/Filter';

export interface WantedSearchCommandBody extends NewCommandBody {
  name: string;
  seriesIds?: number[];
  qualityProfileIds?: number[];
  seriesType?: string[];
  seriesTags?: number[];
  quality?: number[];
  monitored?: boolean;
  includeSpecials?: boolean;
  filter: Record<string, PropertyFilter['value'] | boolean>;
}

const toWantedSearchCommandBody = (
  name: string,
  filters: PropertyFilter[]
): WantedSearchCommandBody => {
  const body: WantedSearchCommandBody = { name, filter: {} };

  for (const f of filters) {
    const value = Array.isArray(f.value) ? f.value : [f.value];

    if (f.key === 'seriesIds') {
      body.seriesIds = value as number[];
    } else if (f.key === 'qualityProfileIds') {
      body.qualityProfileIds = value as number[];
    } else if (f.key === 'seriesType') {
      body.seriesType = value as string[];
    } else if (f.key === 'seriesTags') {
      body.seriesTags = value as number[];
    } else if (f.key === 'quality') {
      body.quality = value as number[];
    } else if (f.key === 'monitored' || f.key === 'includeSpecials') {
      body[f.key] = String(value[0]) === 'true';
    } else if (
      f.key === 'includeUnmonitored' ||
      f.key === 'inQueue' ||
      f.key === 'searched'
    ) {
      body.filter[f.key] = String(value[0]) === 'true';
    } else {
      // statuses, downloadMatches, seasonNumbers, seriesTitle, airedAfter and airedBefore
      body.filter[f.key] = f.value;
    }
  }

  return body;
};

export default toWantedSearchCommandBody;

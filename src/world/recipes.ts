import { WATER_LEVEL } from './constants';
import { BrushRecipe } from './types';

/**
 * Data-driven growing recipes for Forest, Meadow, and Rocks brushes.
 * Each plant kind has its own deterministic jittered grid spacing.
 */
export const BRUSH_RECIPES: Record<'forest' | 'meadow' | 'rocks', BrushRecipe> = {
  forest: {
    layer: 'forest',
    label: 'Forest',
    plants: [
      {
        id: 'pine',
        kindIndex: 1,
        layer: 'forest',
        spacing: 3.3,
        density: 0.72,
        minScale: 9.0, // metres tall
        maxScale: 20.0,
        maxSlope: 0.95,
        minHeight: WATER_LEVEL + 0.35,
        maxHeight: 42,
        waterClearance: 0.45,
      },
      {
        id: 'bush',
        kindIndex: 2,
        layer: 'forest',
        spacing: 2.6,
        density: 0.42,
        minScale: 0.85,
        maxScale: 1.55,
        maxSlope: 0.85,
        minHeight: WATER_LEVEL + 0.25,
        maxHeight: 38,
        waterClearance: 0.35,
      },
      {
        id: 'fern',
        kindIndex: 3,
        layer: 'forest',
        spacing: 1.7,
        density: 0.38,
        minScale: 0.55,
        maxScale: 0.95,
        maxSlope: 0.75,
        minHeight: WATER_LEVEL + 0.2,
        maxHeight: 32,
        waterClearance: 0.28,
      },
    ],
    wildlife: ['squirrels', 'owl', 'songbirds', 'deer', 'fox'],
  },
  meadow: {
    layer: 'meadow',
    label: 'Meadow',
    plants: [
      {
        id: 'flower',
        kindIndex: 4,
        layer: 'meadow',
        spacing: 1.15,
        density: 0.32,
        minScale: 0.52,
        maxScale: 0.95,
        maxSlope: 0.55,
        minHeight: WATER_LEVEL + 0.16,
        maxHeight: 28,
        waterClearance: 0.22,
      },
      {
        id: 'grass',
        kindIndex: 5,
        layer: 'meadow',
        spacing: 0.62,
        density: 0.54,
        minScale: 0.62,
        maxScale: 1.24,
        maxSlope: 0.65,
        minHeight: WATER_LEVEL + 0.12,
        maxHeight: 30,
        waterClearance: 0.16,
      },
    ],
    wildlife: ['butterflies', 'fireflies', 'rabbits', 'deer'],
  },
  rocks: {
    layer: 'rocks',
    label: 'Rocks',
    plants: [
      {
        id: 'boulder',
        kindIndex: 6,
        layer: 'rocks',
        spacing: 2.8,
        density: 0.58,
        minScale: 0.55,
        maxScale: 1.75,
        maxSlope: 1.6,
        minHeight: -2.2,
        maxHeight: 55,
        waterClearance: -1.5, // rocks may sit right in the river bed
      },
    ],
    wildlife: ['fox', 'owl'],
  },
};

export const gutterAnalysisWidth = 480;
const stripCenters = [.20, .32, .44, .56, .68, .80];
const minimumScore = .27;

/** Look for nearly evenly spaced vertical gaps after an editor chooses three or four columns. */
export function suggestColumnGutterPositions(image: ImageData, sourceWidth: number, columns: 3 | 4): number[] | null {
  const { data, width, height } = image;
  if (width !== gutterAnalysisWidth || height < 32 || height > 2048 || sourceWidth < width) return null;

  const histogram = new Int32Array(256);
  const gray = new Uint8Array(width * height);
  for (let pixel = 0; pixel < gray.length; pixel++) {
    const offset = pixel * 4;
    if (data[offset + 3] !== 255) return null;
    const luminance = Math.round(.299 * data[offset] + .587 * data[offset + 1] + .114 * data[offset + 2]);
    gray[pixel] = luminance;
    histogram[luminance]++;
  }

  const quantile = (rank: number) => {
    let seen = 0;
    for (let value = 0; value < histogram.length; value++) {
      seen += histogram[value];
      if (seen > rank) return value;
    }
    return 255;
  };
  const rank = (gray.length - 1) * .60;
  const threshold = quantile(Math.floor(rank)) * (1 - (rank % 1)) + quantile(Math.ceil(rank)) * (rank % 1) - 34;
  const background = gaussianBackground(gray, width, height);
  const localBands: Float64Array[] = [];
  const absoluteBands: Float64Array[] = [];
  for (const center of stripCenters) {
    const start = Math.round((center - .049) * height);
    const end = Math.round((center + .049) * height);
    const local = new Float64Array(width);
    const absolute = new Float64Array(width);
    for (let y = start; y < end; y++) {
      for (let x = 0; x < width; x++) {
        const p = y * width + x;
        if (gray[p] >= 13 && background[p] - gray[p] >= 8) local[x]++;
        if (gray[p] < threshold) absolute[x]++;
      }
    }
    localBands.push(local.map(count => count / (end - start)));
    absoluteBands.push(absolute.map(count => count / (end - start)));
  }

  const begin = Math.round(.12 * width), finish = Math.round(.88 * width);
  let best: number[] | null = null;
  let bestScore = minimumScore;
  for (let pitch = Math.round(width * .58 / columns); pitch <= Math.round(width * 1.08 / columns); pitch += 2) {
    const radius = Math.round(pitch * .09);
    for (const bands of [localBands, absoluteBands]) {
      const scores = gutterEvidence(bands, pitch, begin, finish);
      const peaks = new Int16Array(width);
      for (let x = begin; x < finish; x++) {
        let maximum = Number.NEGATIVE_INFINITY;
        for (let position = x - radius; position <= x + radius; position++) {
          const score = scores[position] - .002 * Math.abs(position - x);
          if (score > maximum) {
            maximum = score;
            peaks[x] = position;
          }
        }
      }
      for (let first = begin; first < finish - (columns - 2) * pitch; first++) {
        const second = first + pitch, last = first + (columns - 2) * pitch;
        const a = peaks[first], b = peaks[second], end = peaks[last];
        if (a - pitch / 2 < width * .035 || end + pitch / 2 > width * .965) continue;
        let weakest = Math.min(scores[a], scores[b]);
        let strength = scores[a] + scores[b];
        let displacement = Math.abs(a - first) + Math.abs(b - second);
        if (columns === 4) {
          weakest = Math.min(weakest, scores[end]);
          strength += scores[end];
          displacement += Math.abs(end - last);
        }
        if (weakest < .16) continue;
        const quality = .7 * strength / (columns - 1) + .3 * weakest - .002 * displacement;
        if (quality > bestScore) {
          bestScore = quality;
          best = columns === 3 ? [a, b] : [a, b, end];
        }
      }
    }
  }
  return best?.map(x => Math.round(x * sourceWidth / width)) ?? null;
}

function gutterEvidence(bands: Float64Array[], pitch: number, begin: number, finish: number): Float64Array {
  const width = bands[0].length;
  const sideOffset = Math.round(pitch * .28);
  const gap = bands.map(band => windowMeans(band, Math.max(1, Math.round(pitch * .04))));
  const near = bands.map(band => windowMeans(band, Math.round(pitch * .13)));
  const evidence = new Float64Array(width);
  const ratios = new Float64Array(bands.length);
  for (let x = begin; x < finish; x++) {
    let support = 0;
    for (let band = 0; band < bands.length; band++) {
      const side = Math.min(near[band][x - sideOffset], near[band][x + sideOffset]);
      const relative = (side - gap[band][x]) / Math.max(side, .028);
      if (side >= .035 && relative >= .28) support++;
      ratios[band] = Math.max(relative, -.60);
    }
    if (support < 4) continue;
    ratios.sort();
    // Linear 43rd percentile across six writing bands.
    evidence[x] = ratios[2] * .85 + ratios[3] * .15;
  }
  return evidence;
}

function windowMeans(band: Float64Array, radius: number): Float64Array {
  const width = band.length;
  const prefix = new Float64Array(width + 1);
  for (let i = 0; i < width; i++) prefix[i + 1] = prefix[i] + band[i];
  return band.map((_, x) => {
    const start = x - radius, end = x + radius + 1;
    const padded = Math.max(0, -start) * band[0] + Math.max(0, end - width) * band[width - 1];
    return (prefix[Math.min(end, width)] - prefix[Math.max(start, 0)] + padded) / (2 * radius + 1);
  });
}

function gaussianBackground(gray: Uint8Array, width: number, height: number): Float32Array {
  const radius = 16;
  const weights = Array.from({ length: 2 * radius + 1 }, (_, index) => Math.exp(-.5 * ((index - radius) / 4) ** 2));
  const mass = weights.reduce((sum, weight) => sum + weight, 0);
  const horizontal = new Float32Array(gray.length);
  const blurred = new Float32Array(gray.length);
  for (let y = 0; y < height; y++) {
    const row = y * width;
    for (let x = 0; x < width; x++) {
      let sum = 0;
      for (let dx = -radius; dx <= radius; dx++)
        sum += weights[dx + radius] * gray[row + Math.max(0, Math.min(width - 1, x + dx))];
      horizontal[row + x] = sum / mass;
    }
  }
  for (let y = 0; y < height; y++) {
    const row = y * width;
    for (let x = 0; x < width; x++) {
      let sum = 0;
      for (let dy = -radius; dy <= radius; dy++)
        sum += weights[dy + radius] * horizontal[Math.max(0, Math.min(height - 1, y + dy)) * width + x];
      blurred[row + x] = sum / mass;
    }
  }
  return blurred;
}

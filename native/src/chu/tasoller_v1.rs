use super::{ChusanData, ChusanParser};

pub struct TasollerV1Parser;

impl ChusanParser for TasollerV1Parser {
    fn required_len(&self) -> usize {
        11
    }

    fn get_name(&self) -> &'static str {
        "TasollerV1"
    }

    fn parse(&self, raw: &[u8]) -> ChusanData {
        if raw.len() < self.required_len() {
            return ChusanData::default();
        }

        let mut data = ChusanData::default();

        // opbtn: bit0 = FN1 (test), bit1 = FN2 (service).
        let opbtn = (raw[3] >> 3) & 1 | (raw[3] >> 1) & 2;
        data.test = (opbtn & 1) != 0;
        data.service = (opbtn & 2) != 0;

        // IR1-6
        let beams = (raw[3] >> 4) | ((raw[4] & 3) << 4);
        for i in 0..6 {
            data.air[i] = ((beams >> i) & 1) != 0;
        }

        // Slider bits: raw[4..] expanded LSB-first, skip 2 bits, take 32.
        // i even -> slider[30-i], i odd -> slider[32-i], value = bit * 255.
        for i in 0..32usize {
            let bit_pos = i + 2;
            let byte = raw[4 + bit_pos / 8];
            let bit = (byte >> (bit_pos % 8)) & 1;
            let target = if i % 2 == 0 { 30 - i } else { 32 - i };
            data.slider[target] = bit * 255;
        }

        data
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn tasoller_v1_parse_key_fields() {
        let parser = TasollerV1Parser;
        assert_eq!(parser.required_len(), 11);

        // FN1 pressed (bit3), FN2 not (bit2); IR1/IR3 in raw[3] bits4/6,
        // IR5 in raw[4] bit0 (IR6 bit1 = 0).
        let mut raw = vec![0u8; 11];
        raw[3] = 0b0101_1000;
        // raw[4] bit0 = IR5, bit2 = slider i0, bit4 = slider i2.
        raw[4] = 0b0001_0101;
        // slider i30/i31 are raw[8] bits0/1.
        raw[8] = 0b0000_0011;

        let data = parser.parse(&raw);
        assert!(data.test);
        assert!(!data.service);
        assert_eq!(data.air, [true, false, true, false, true, false]);
        assert_eq!(data.slider[30], 255); // i=0
        assert_eq!(data.slider[28], 255); // i=2 (even -> 30-2)
        assert_eq!(data.slider[31], 0); // i=1 not set
        assert_eq!(data.slider[0], 255); // i=30 (even -> 30-30)
        assert_eq!(data.slider[1], 255); // i=31 (odd -> 32-31)
    }

    #[test]
    fn tasoller_v1_fn2_is_service_and_ir6() {
        let parser = TasollerV1Parser;

        let mut raw = vec![0u8; 11];
        raw[3] = 0b0000_0100; // FN2 (bit2) only
        raw[4] = 0b0000_0010; // IR6 (bit1) only; slider bits stay 0

        let data = parser.parse(&raw);
        assert!(!data.test);
        assert!(data.service);
        assert_eq!(data.air, [false, false, false, false, false, true]);
        assert_eq!(data.slider, [0u8; 32]);

        // Too-short input yields default (all-zero) data.
        let short = parser.parse(&raw[..10]);
        assert!(!short.test);
        assert!(!short.service);
        assert_eq!(short.air, [false; 6]);
    }
}
